using System.Globalization;
using System.Security.Principal;
using System.Text.Json;

namespace Cham.Core.SystemIntegration;

/// <summary>What the machine currently has configured.</summary>
public sealed record SystemSnapshot(
    string TimeZoneId,
    string IanaZoneId,
    string UiLanguage,
    string SystemLocale,
    string Culture,
    IReadOnlyList<string> InstalledLanguages,
    int? GeoId,
    bool IsAdministrator,
    bool UiLanguageOverridden)
{
    public static SystemSnapshot Unknown { get; } = new(
        TimeZoneInfo.Local.Id,
        TimeZoneInfo.Local.Id,
        CultureInfo.CurrentUICulture.Name,
        CultureInfo.CurrentCulture.Name,
        CultureInfo.CurrentCulture.Name,
        [],
        null,
        false,
        false);
}

/// <summary>
/// Reads the real Windows state through one PowerShell round-trip. Windows exposes
/// the language-list and UI override only through these cmdlets.
/// </summary>
public sealed class SystemStateProbe
{
    private const string Script = """
        $ErrorActionPreference = 'SilentlyContinue'
        [Console]::OutputEncoding = [System.Text.Encoding]::UTF8
        $uiOverride = $null
        try { $uiOverride = (Get-WinUILanguageOverride).Name } catch { }
        $list = @()
        try { $list = @((Get-WinUserLanguageList).LanguageTag) } catch { }
        $geo = $null
        try { $geo = [int](Get-WinHomeLocation).GeoId } catch { }
        $admin = $false
        try {
          $admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
        } catch { }
        $payload = [ordered]@{
          timeZone     = (Get-TimeZone).Id
          uiLanguage   = (Get-UICulture).Name
          uiOverride   = $uiOverride
          systemLocale = (Get-WinSystemLocale).Name
          culture      = (Get-Culture).Name
          languages    = $list
          geoId        = $geo
          admin        = $admin
        }
        $payload | ConvertTo-Json -Compress
        """;

    public async Task<SystemSnapshot> ReadAsync(CancellationToken cancellationToken = default)
    {
        var psi = new System.Diagnostics.ProcessStartInfo("powershell.exe")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8,
        };
        psi.ArgumentList.Add("-NoLogo");
        psi.ArgumentList.Add("-NoProfile");
        psi.ArgumentList.Add("-NonInteractive");
        psi.ArgumentList.Add("-ExecutionPolicy");
        psi.ArgumentList.Add("Bypass");
        psi.ArgumentList.Add("-Command");
        psi.ArgumentList.Add(Script);

        var result = await ProcessRunner.RunAsync(psi, TimeSpan.FromSeconds(15), cancellationToken)
            .ConfigureAwait(false);
        if (!result.Ok || string.IsNullOrWhiteSpace(result.StandardOutput))
        {
            return Fallback();
        }

        try
        {
            using var doc = JsonDocument.Parse(result.StandardOutput);
            var root = doc.RootElement;
            var languages = new List<string>();
            if (root.TryGetProperty("languages", out var langs))
            {
                if (langs.ValueKind == JsonValueKind.Array)
                {
                    languages.AddRange(langs.EnumerateArray()
                        .Where(e => e.ValueKind == JsonValueKind.String)
                        .Select(e => e.GetString()!)
                        .Where(s => !string.IsNullOrWhiteSpace(s)));
                }
                else if (langs.ValueKind == JsonValueKind.String && langs.GetString() is { Length: > 0 } single)
                {
                    languages.Add(single);
                }
            }

            var overrideTag = Str(root, "uiOverride");
            return new SystemSnapshot(
                Str(root, "timeZone") ?? TimeZoneInfo.Local.Id,
                string.Empty,
                Str(root, "uiLanguage") ?? CultureInfo.CurrentUICulture.Name,
                Str(root, "systemLocale") ?? Str(root, "culture") ?? CultureInfo.CurrentCulture.Name,
                Str(root, "culture") ?? CultureInfo.CurrentCulture.Name,
                languages,
                root.TryGetProperty("geoId", out var geo) && geo.ValueKind == JsonValueKind.Number ? geo.GetInt32() : null,
                root.TryGetProperty("admin", out var admin) && admin.ValueKind == JsonValueKind.True,
                !string.IsNullOrWhiteSpace(overrideTag));
        }
        catch (JsonException)
        {
            return Fallback();
        }
    }

    public static bool IsElevated()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static SystemSnapshot Fallback() => new(
        TimeZoneInfo.Local.Id,
        string.Empty,
        CultureInfo.CurrentUICulture.Name,
        CultureInfo.CurrentCulture.Name,
        CultureInfo.CurrentCulture.Name,
        [],
        null,
        IsElevated(),
        false);

    private static string? Str(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
