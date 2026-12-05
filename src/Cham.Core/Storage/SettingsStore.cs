using System.Text.Json;
using Cham.Core.Models;

namespace Cham.Core.Storage;

/// <summary>JSON settings file with atomic writes and corruption tolerance.</summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
    };

    private readonly object _gate = new();

    public SettingsStore(string? path = null) => Path = path ?? DefaultPath;

    public string Path { get; }

    public static string DefaultPath => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Cham",
        "settings.json");

    public AppSettings Load()
    {
        lock (_gate)
        {
            try
            {
                if (!File.Exists(Path))
                {
                    return new AppSettings();
                }

                var json = File.ReadAllText(Path);
                return JsonSerializer.Deserialize<AppSettings>(json, Options) ?? new AppSettings();
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
            {
                TryQuarantine();
                return new AppSettings();
            }
        }
    }

    public void Save(AppSettings settings)
    {
        lock (_gate)
        {
            var directory = System.IO.Path.GetDirectoryName(Path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            var temp = Path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(settings, Options));
            if (File.Exists(Path))
            {
                File.Replace(temp, Path, null);
            }
            else
            {
                File.Move(temp, Path);
            }
        }
    }

    private void TryQuarantine()
    {
        try
        {
            if (File.Exists(Path))
            {
                File.Move(Path, Path + ".broken", overwrite: true);
            }
        }
        catch (Exception)
        {
            // best effort only
        }
    }
}
