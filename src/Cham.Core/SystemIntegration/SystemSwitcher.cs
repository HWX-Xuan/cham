using Cham.Core.Models;

namespace Cham.Core.SystemIntegration;

public sealed record SwitchResult(
    WriteOutcome TimeZone,
    WriteOutcome Language,
    string TimeZoneId,
    string LanguageTag)
{
    public bool LanguageApplied => Language.ErrorKey != "skipped";

    public bool Success => TimeZone.Success && (!LanguageApplied || Language.Success);

    public bool AnySuccess => TimeZone.Success || (LanguageApplied && Language.Success);

    public bool RestartRequired => LanguageApplied && Language.Success && Language.RestartRequired;
}

/// <summary>Applies a country choice: time zone first, then language.</summary>
public sealed class SystemSwitcher(TimeZoneService timeZones, LanguageService languages)
{
    public async Task<SwitchResult> ApplyAsync(
        TimeZoneOption zone,
        LanguageOption? language,
        string countryCode,
        bool setUiLanguage,
        IReadOnlyList<string> installedLanguages,
        CancellationToken cancellationToken = default)
    {
        var tzOutcome = await timeZones.ApplyAsync(zone, cancellationToken).ConfigureAwait(false);

        WriteOutcome langOutcome;
        var languageTag = language?.Tag ?? string.Empty;
        if (language is null || string.IsNullOrWhiteSpace(languageTag))
        {
            langOutcome = new WriteOutcome(false, "skipped");
        }
        else
        {
            var effective = LanguageService.ResolveInstalledTag(languageTag, installedLanguages)
                ?? LanguageService.Qualify(languageTag, countryCode);
            langOutcome = await languages
                .ApplyAsync(effective, countryCode, setUiLanguage, cancellationToken)
                .ConfigureAwait(false);
            languageTag = effective;
        }

        return new SwitchResult(tzOutcome, langOutcome, zone.WindowsId, languageTag);
    }
}

/// <summary>Debounce + cooldown rules for automatic switching based on IP geolocation.</summary>
public sealed class AutoSwitchPolicy
{
    public AutoSwitchPolicy(TimeSpan? cooldown = null)
        => Cooldown = cooldown ?? TimeSpan.FromMinutes(10);

    public TimeSpan Cooldown { get; }

    public bool ShouldSwitch(
        string? detectedCountry,
        string? currentCountry,
        AppSettings settings,
        DateTimeOffset now,
        out string reason)
    {
        if (!settings.AutoSwitchEnabled)
        {
            reason = "auto-switch disabled";
            return false;
        }

        if (string.IsNullOrWhiteSpace(detectedCountry))
        {
            reason = "no detected country";
            return false;
        }

        if (string.Equals(detectedCountry, currentCountry, StringComparison.OrdinalIgnoreCase))
        {
            reason = "already on detected country";
            return false;
        }

        if (settings.LastAutoSwitchUtc is { } last && now - last < Cooldown)
        {
            reason = "cooldown";
            return false;
        }

        reason = "ok";
        return true;
    }
}
