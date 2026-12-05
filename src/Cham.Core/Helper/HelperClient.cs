using System.ComponentModel;
using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

namespace Cham.Core.Helper;

public enum HelperConnectResult
{
    Connected,
    ElevationCancelled,
    NotFound,
    Failed,
}

public sealed record HelperCallResult(bool Ok, string? Message, HelperConnectResult Connect = HelperConnectResult.Connected)
{
    public static HelperCallResult Fail(string message, HelperConnectResult connect = HelperConnectResult.Failed) =>
        new(false, message, connect);
}

/// <summary>
/// Talks to <c>Cham.Helper.exe</c> over a named pipe, launching it with an elevated
/// token (UAC) the first time an operation needs administrator rights.
/// </summary>
public sealed class HelperClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    private NamedPipeClientStream? _pipe;
    private StreamWriter? _writer;
    private StreamReader? _reader;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public bool IsConnected => _pipe?.IsConnected == true;

    public static string ResolveExecutablePath()
    {
        var beside = Path.Combine(AppContext.BaseDirectory, HelperChannel.ExecutableName);
        return File.Exists(beside) ? beside : HelperChannel.ExecutableName;
    }

    public async Task<HelperCallResult> ConnectAsync(TimeSpan timeout, bool launchIfMissing, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (IsConnected)
            {
                return new HelperCallResult(true, null);
            }

            var connected = await TryConnectAsync(TimeSpan.FromMilliseconds(600), cancellationToken).ConfigureAwait(false);
            if (connected)
            {
                return new HelperCallResult(true, null);
            }

            if (!launchIfMissing)
            {
                return HelperCallResult.Fail("helper not running", HelperConnectResult.NotFound);
            }

            var launch = TryLaunchElevated();
            switch (launch)
            {
                case HelperConnectResult.ElevationCancelled:
                    return HelperCallResult.Fail("elevation cancelled", HelperConnectResult.ElevationCancelled);
                case HelperConnectResult.NotFound:
                    return HelperCallResult.Fail("helper executable not found", HelperConnectResult.NotFound);
            }

            var deadline = DateTime.UtcNow + timeout;
            while (DateTime.UtcNow < deadline)
            {
                if (await TryConnectAsync(TimeSpan.FromSeconds(1), cancellationToken).ConfigureAwait(false))
                {
                    return new HelperCallResult(true, null);
                }

                await Task.Delay(250, cancellationToken).ConfigureAwait(false);
            }

            return HelperCallResult.Fail("helper did not start in time");
        }
        catch (OperationCanceledException)
        {
            return HelperCallResult.Fail("cancelled");
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<HelperCallResult> SendAsync(HelperRequest request, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_writer is null || _reader is null || !IsConnected)
            {
                return HelperCallResult.Fail("helper not connected", HelperConnectResult.NotFound);
            }

            await _writer.WriteLineAsync(JsonSerializer.Serialize(request, JsonOptions)).ConfigureAwait(false);
            await _writer.FlushAsync(cancellationToken).ConfigureAwait(false);

            var line = await ReadLineWithTimeoutAsync(TimeSpan.FromSeconds(30), cancellationToken).ConfigureAwait(false);
            if (line is null)
            {
                Disconnect();
                return HelperCallResult.Fail("helper timed out");
            }

            var response = JsonSerializer.Deserialize<HelperResponse>(line, JsonOptions);
            return new HelperCallResult(response?.Ok == true, response?.Message);
        }
        catch (IOException ex)
        {
            Disconnect();
            return HelperCallResult.Fail(ex.Message);
        }
        catch (OperationCanceledException)
        {
            return HelperCallResult.Fail("cancelled");
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<string?> ReadLineWithTimeoutAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(timeout);
        try
        {
            return await _reader!.ReadLineAsync(cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    private async Task<bool> TryConnectAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        var pipe = new NamedPipeClientStream(".", HelperChannel.PipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(timeout);
            await pipe.ConnectAsync(cts.Token).ConfigureAwait(false);
            _pipe = pipe;
            _reader = new StreamReader(pipe, new UTF8Encoding(false));
            _writer = new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true };
            return true;
        }
        catch (Exception)
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
            return false;
        }
    }

    private static HelperConnectResult TryLaunchElevated()
    {
        var path = ResolveExecutablePath();
        if (!File.Exists(path))
        {
            return HelperConnectResult.NotFound;
        }

        try
        {
            var startInfo = new ProcessStartInfo(path)
            {
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = Path.GetDirectoryName(path)!,
            };
            using var process = Process.Start(startInfo);
            return HelperConnectResult.Connected;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            // ERROR_CANCELLED — the user declined the UAC prompt.
            return HelperConnectResult.ElevationCancelled;
        }
        catch (Exception)
        {
            return HelperConnectResult.Failed;
        }
    }

    private void Disconnect()
    {
        try
        {
            _reader?.Dispose();
            _writer?.Dispose();
            _pipe?.Dispose();
        }
        catch (Exception)
        {
            // ignore teardown failures
        }
        finally
        {
            _reader = null;
            _writer = null;
            _pipe = null;
        }
    }
}
