namespace Cham.Core.Models;

/// <summary>Persisted user preferences, stored in <c>%APPDATA%\Cham\settings.json</c>.</summary>
public sealed class AppSettings
{
    public const string AutoLanguage = "auto";

    /// <summary>UI language: <c>auto</c>, <c>zh-Hans</c> or <c>en</c>.</summary>
    public string UiLanguage { get; set; } = AutoLanguage;

    /// <summary>Theme: <c>auto</c>, <c>light</c> or <c>dark</c>.</summary>
    public string Theme { get; set; } = "auto";

    /// <summary>Country codes the user pinned.</summary>
    public List<string> Favorites { get; set; } = [];

    /// <summary>Countries whose language must be left alone; only the time zone changes.</summary>
    public List<string> SkipLanguage { get; set; } = [];

    /// <summary>Language tags the user chose NOT to apply to Windows. Absent = apply.</summary>
    public List<string> DisabledSwitchLanguages { get; set; } = [];

    public bool AutoDetectOnStartup { get; set; } = true;

    /// <summary>Which art the notification area shows: the Cham logo or favourite flags.</summary>
    public string TrayIconMode { get; set; } = "brand";

    /// <summary>How many favourite flags to pin next to the taskbar (1-5).</summary>
    public int TrayFavoriteCount { get; set; } = 1;

    /// <summary>Master switch for anything that talks to the IP location services.</summary>
    public bool AutoDetectEnabled { get; set; } = true;

    /// <summary>When set, a detected country only raises a notification; the user applies it.</summary>
    public bool AutoSwitchConfirmOnly { get; set; }

    public bool AutoSwitchEnabled { get; set; }

    public bool NotifyOnAutoSwitch { get; set; } = true;

    public bool LaunchOnStartup { get; set; }

    public bool MinimizeToTray { get; set; } = true;

    /// <summary>True once the tray hint toast was shown.</summary>
    public bool TrayHintShown { get; set; }

    public string? PreferredProvider { get; set; }

    public DateTimeOffset? LastAutoSwitchUtc { get; set; }

    public string? LastDetectedCountry { get; set; }

    public AppSettings Clone() => new()
    {
        UiLanguage = UiLanguage,
        Theme = Theme,
        Favorites = [.. Favorites],
        SkipLanguage = [.. SkipLanguage],
        DisabledSwitchLanguages = [.. DisabledSwitchLanguages],
        TrayIconMode = TrayIconMode,
        TrayFavoriteCount = TrayFavoriteCount,
        AutoDetectOnStartup = AutoDetectOnStartup,
        AutoDetectEnabled = AutoDetectEnabled,
        AutoSwitchConfirmOnly = AutoSwitchConfirmOnly,
        AutoSwitchEnabled = AutoSwitchEnabled,
        NotifyOnAutoSwitch = NotifyOnAutoSwitch,
        LaunchOnStartup = LaunchOnStartup,
        MinimizeToTray = MinimizeToTray,
        TrayHintShown = TrayHintShown,
        PreferredProvider = PreferredProvider,
        LastAutoSwitchUtc = LastAutoSwitchUtc,
        LastDetectedCountry = LastDetectedCountry,
    };
}
