using System.IO;

namespace Cham.App.Infrastructure;

/// <summary>Append-only diagnostics shared by the shell and the tray host.</summary>
internal static class DiagnosticsLog
{
    private static readonly object Gate = new();
    private static string? _path;

    public static void Write(string message)
    {
        try
        {
            lock (Gate)
            {
                _path ??= Path.Combine(Path.GetTempPath(), "Cham");
                Directory.CreateDirectory(_path);
                File.AppendAllText(
                    Path.Combine(_path, "app.log"),
                    $"{DateTimeOffset.Now:O} {message}{Environment.NewLine}");
            }
        }
        catch (Exception)
        {
            // Logging must never take the app down.
        }
    }
}
