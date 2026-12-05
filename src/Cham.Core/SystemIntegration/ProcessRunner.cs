using System.Diagnostics;
using System.Text;

namespace Cham.Core.SystemIntegration;

public sealed record ProcessResult(int ExitCode, string StandardOutput, string StandardError)
{
    public bool Ok => ExitCode == 0;
}

/// <summary>Thin, allocation-friendly wrapper around <see cref="Process"/> for CLI tools.</summary>
public static class ProcessRunner
{
    public static Task<ProcessResult> RunAsync(
        string fileName,
        IEnumerable<string> arguments,
        TimeSpan? timeout = null,
        CancellationToken cancellationToken = default)
    {
        var psi = new ProcessStartInfo(fileName)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var argument in arguments)
        {
            psi.ArgumentList.Add(argument);
        }

        return RunAsync(psi, timeout ?? TimeSpan.FromSeconds(20), cancellationToken);
    }

    public static async Task<ProcessResult> RunAsync(
        ProcessStartInfo psi,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        using var process = new Process { StartInfo = psi };
        if (!process.Start())
        {
            return new ProcessResult(-1, "", "process did not start");
        }

        var stdout = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var stderr = process.StandardError.ReadToEndAsync(CancellationToken.None);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(timeout);

        try
        {
            await process.WaitForExitAsync(cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                process.Kill(true);
            }
            catch (Exception)
            {
                // the process already exited
            }

            return new ProcessResult(-2, await Safe(stdout), await Safe(stderr));
        }

        return new ProcessResult(process.ExitCode, await Safe(stdout), await Safe(stderr));
    }

    private static async Task<string> Safe(Task<string> task)
    {
        try
        {
            return await task.ConfigureAwait(false);
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }
}
