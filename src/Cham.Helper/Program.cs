using System.IO.Pipes;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using Cham.Core.Helper;
using Cham.Core.SystemIntegration;

namespace Cham.Helper;

/// <summary>
/// Elevation helper. Listens on a named pipe and performs the two privileged
/// operations the UI needs: writing the time zone and toggling the time-zone
/// auto-update service. Everything else is rejected.
/// </summary>
internal static class Program
{
    private const string MutexName = @"Global\Cham.Helper.Singleton.v1";
    private static readonly TimeSpan IdleTimeout = TimeSpan.FromMinutes(15);
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    private static async Task<int> Main()
    {
        using var mutex = new Mutex(initiallyOwned: false, MutexName);
        if (!mutex.WaitOne(TimeSpan.Zero))
        {
            return 0; // another helper is already serving the pipe
        }

        if (!IsAdministrator())
        {
            Log("helper started without administrator rights; exiting");
            return 2;
        }

        using var idle = new CancellationTokenSource(IdleTimeout);
        Log("helper started");

        while (!idle.IsCancellationRequested)
        {
            using var server = new NamedPipeServerStream(
                HelperChannel.PipeName,
                PipeDirection.InOut,
                1,
                PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous);

            try
            {
                await server.WaitForConnectionAsync(idle.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            idle.CancelAfter(IdleTimeout);
            await ServeAsync(server).ConfigureAwait(false);
        }

        Log("helper exiting");
        return 0;
    }

    private static async Task ServeAsync(NamedPipeServerStream server)
    {
        using var reader = new StreamReader(server, new UTF8Encoding(false), leaveOpen: true);
        using var writer = new StreamWriter(server, new UTF8Encoding(false), leaveOpen: true)
        {
            AutoFlush = true,
        };

        while (server.IsConnected)
        {
            string? line;
            try
            {
                line = await reader.ReadLineAsync().ConfigureAwait(false);
            }
            catch (IOException)
            {
                return;
            }

            if (line is null)
            {
                return;
            }

            HelperResponse response;
            HelperRequest? request = null;
            try
            {
                request = JsonSerializer.Deserialize<HelperRequest>(line, Json);
                response = request is null
                    ? new HelperResponse(false, "empty request")
                    : await HandleAsync(request).ConfigureAwait(false);
            }
            catch (JsonException)
            {
                response = new HelperResponse(false, "malformed request");
            }

            await writer.WriteLineAsync(JsonSerializer.Serialize(response, Json)).ConfigureAwait(false);
            if (request?.Op == HelperRequest.Shutdown)
            {
                Environment.Exit(0);
            }
        }
    }

    private static async Task<HelperResponse> HandleAsync(HelperRequest request)
    {
        switch (request.Op)
        {
            case HelperRequest.Ping:
                return new HelperResponse(true, "pong");
            case HelperRequest.SetTimeZone:
                return await SetTimeZoneAsync(request).ConfigureAwait(false);
            case HelperRequest.SetAutoTimeZone:
                return await SetAutoTimeZoneAsync(request.Enabled == true).ConfigureAwait(false);
            default:
                Log($"rejected op '{request.Op}'");
                return new HelperResponse(false, "operation not allowed");
        }
    }

    private static async Task<HelperResponse> SetTimeZoneAsync(HelperRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.WindowsId) || request.WindowsId.Length > 128)
        {
            return new HelperResponse(false, "invalid zone id");
        }

        // A pending "set time zone automatically" would overwrite the choice.
        await ProcessRunner.RunAsync("sc.exe", ["config", "tzautoupdate", "start=", "demand"], TimeSpan.FromSeconds(10))
            .ConfigureAwait(false);

        var result = await ProcessRunner.RunAsync(
            "tzutil.exe",
            ["/s", request.WindowsId],
            TimeSpan.FromSeconds(20)).ConfigureAwait(false);
        if (result.Ok)
        {
            Log($"time zone set to {request.WindowsId}");
            return new HelperResponse(true, request.WindowsId);
        }

        if (!string.IsNullOrWhiteSpace(request.LegacyId))
        {
            var legacy = await ProcessRunner
                .RunAsync("tzutil.exe", ["/s", request.LegacyId], TimeSpan.FromSeconds(20))
                .ConfigureAwait(false);
            if (legacy.Ok)
            {
                Log($"time zone set to legacy id {request.LegacyId}");
                return new HelperResponse(true, request.LegacyId);
            }
        }

        Log($"tzutil failed: {result.StandardError}");
        return new HelperResponse(false, string.IsNullOrWhiteSpace(result.StandardError) ? "tzutil failed" : result.StandardError.Trim());
    }

    private static async Task<HelperResponse> SetAutoTimeZoneAsync(bool enabled)
    {
        var mode = enabled ? "auto" : "demand";
        var result = await ProcessRunner
            .RunAsync("sc.exe", ["config", "tzautoupdate", "start=", mode], TimeSpan.FromSeconds(10))
            .ConfigureAwait(false);
        if (enabled)
        {
            await ProcessRunner.RunAsync("sc.exe", ["start", "tzautoupdate"], TimeSpan.FromSeconds(10))
                .ConfigureAwait(false);
        }

        return new HelperResponse(result.Ok, result.Ok ? mode : result.StandardError.Trim());
    }

    private static bool IsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }

    private static void Log(string message)
    {
        try
        {
            var directory = Path.Combine(Path.GetTempPath(), "Cham");
            Directory.CreateDirectory(directory);
            File.AppendAllText(
                Path.Combine(directory, "helper.log"),
                $"{DateTimeOffset.Now:O} {message}{Environment.NewLine}");
        }
        catch (Exception)
        {
            // logging must never break the helper
        }
    }
}
