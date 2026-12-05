using System.Globalization;
using System.Text;

namespace Cham.Core.SystemIntegration;

/// <summary>Applies the display language, regional format and home location through PowerShell.</summary>
public sealed class LanguageService
{
    private static readonly System.Text.RegularExpressions.Regex TagPattern =
        new("^[a-zA-Z]{2,8}(-[a-zA-Z0-9]{1,8})*$", System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>Picks the installed tag that best matches a requested language (en → en-US).</summary>
    public static string? ResolveInstalledTag(string languageTag, IReadOnlyList<string> installed)
    {
        if (!TagPattern.IsMatch(languageTag))
        {
            return null;
        }

        bool Same(string tag) => string.Equals(tag, languageTag, StringComparison.OrdinalIgnoreCase);
        var exact = installed.FirstOrDefault(Same);
        if (exact is not null)
        {
            return exact;
        }

        // zh-Hans → zh-Hans-CN, ja → ja-JP
        return installed
            .Where(tag => tag.StartsWith(languageTag + "-", StringComparison.OrdinalIgnoreCase))
            .OrderBy(tag => tag.Length)
            .FirstOrDefault();
    }

    /// <summary>Builds a region-qualified tag so Windows treats the choice as country-specific.</summary>
    public static string Qualify(string languageTag, string countryCode)
    {
        if (!TagPattern.IsMatch(languageTag) || countryCode.Length != 2)
        {
            return languageTag;
        }

        var parts = languageTag.Split('-');
        var hasRegion = parts.Length > 1 && parts[^1].Length == 2 && parts[^1].All(char.IsLetter);
        return hasRegion ? languageTag : $"{languageTag}-{countryCode.ToUpperInvariant()}";
    }

    public async Task<WriteOutcome> ApplyAsync(
        string effectiveTag,
        string countryCode,
        bool setUiLanguage,
        CancellationToken cancellationToken = default)
    {
        if (!TagPattern.IsMatch(effectiveTag))
        {
            return WriteOutcome.Fail("error.invalidLanguageTag", effectiveTag);
        }

        var script = BuildScript(effectiveTag, countryCode, setUiLanguage);
        var result = await ProcessRunner
            .RunAsync(
                "powershell.exe",
                ["-NoLogo", "-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-Command", script],
                TimeSpan.FromSeconds(45),
                cancellationToken)
            .ConfigureAwait(false);

        var output = result.StandardOutput.Trim();
        if (result.ExitCode == 3 || output.Contains("MISSING", StringComparison.Ordinal))
        {
            return WriteOutcome.Fail("error.languagePackMissing", effectiveTag);
        }

        if (result.ExitCode != 0 || output.Contains("ERR:", StringComparison.Ordinal))
        {
            return WriteOutcome.Fail("error.languageApplyFailed", $"{result.StandardError} {output}".Trim());
        }

        return WriteOutcome.Ok(restartRequired: true);
    }

    private static string BuildScript(string tag, string countryCode, bool setUiLanguage)
    {
        var sb = new StringBuilder();
        sb.AppendLine("$ErrorActionPreference='Stop'");
        sb.AppendLine("[Console]::OutputEncoding=[System.Text.Encoding]::UTF8");
        sb.AppendLine(CultureInfo.InvariantCulture, $"$tag='{tag}'");
        sb.AppendLine(CultureInfo.InvariantCulture, $"$cc='{countryCode.ToUpperInvariant()}'");
        sb.AppendLine("try { $existing=@((Get-WinUserLanguageList).LanguageTag) } catch { $existing=@() }");
        sb.AppendLine("if (-not ($existing -contains $tag)) { [Console]::Out.WriteLine('MISSING'); exit 3 }");
        sb.AppendLine("try {");
        sb.AppendLine("  $list = New-WinUserLanguageList $tag");
        sb.AppendLine("  foreach ($l in (Get-WinUserLanguageList)) { if ($l.LanguageTag -ne $tag) { $list.Add($l) } }");
        sb.AppendLine("  Set-WinUserLanguageList $list -Force");
        sb.AppendLine("  Set-Culture $tag");
        sb.AppendLine("  try { $ri=[System.Globalization.RegionInfo]::new(\"en-$cc\"); Set-WinHomeLocation -GeoId $ri.GeoId } catch { }");
        if (setUiLanguage)
        {
            sb.AppendLine("  try { Set-WinUILanguageOverride -Language (New-Object System.Globalization.CultureInfo($tag)) } catch { }");
        }

        sb.AppendLine("  [Console]::Out.WriteLine('OK')");
        sb.AppendLine("} catch { [Console]::Out.WriteLine('ERR:' + $_.Exception.Message); exit 4 }");
        return sb.ToString();
    }
}
