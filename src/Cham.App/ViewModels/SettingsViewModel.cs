using Cham.App.Infrastructure;
using Cham.Core.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Cham.App.ViewModels;

public sealed record Choice(string Value, string Label);

/// <summary>Backs the settings window; every change is written through immediately.</summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly AppHost _host;

    public SettingsViewModel(AppHost host)
    {
        _host = host;
        ThemeChoices =
        [
            new Choice("auto", Loc.Get("settings.theme.auto")),
            new Choice("light", Loc.Get("settings.theme.light")),
            new Choice("dark", Loc.Get("settings.theme.dark")),
        ];
        LanguageChoices =
        [
            new Choice("auto", Loc.Get("settings.lang.auto")),
            new Choice("zh-Hans", Loc.Get("settings.lang.zh")),
            new Choice("en", Loc.Get("settings.lang.en")),
        ];
        ProviderChoices =
        [
            new Choice("", Loc.Get("settings.provider.auto")),
            new Choice("ipapi.co", "ipapi.co"),
            new Choice("ipwho.is", "ipwho.is"),
            new Choice("ipinfo.io", "ipinfo.io"),
            new Choice("freeipapi.com", "freeipapi.com"),
        ];

        TrayModeChoices =
        [
            new Choice("brand", Loc.Get("settings.trayMode.brand")),
            new Choice("favorites", Loc.Get("settings.trayMode.favorites")),
        ];

        _trayIconMode = host.Settings.TrayIconMode;
        _trayFavoriteCount = Math.Clamp(host.Settings.TrayFavoriteCount, 1, 5);
        _theme = host.Settings.Theme;
        _uiLanguageMode = host.Settings.UiLanguage;
        _preferredProvider = host.Settings.PreferredProvider ?? "";
    }

    public IReadOnlyList<Choice> ThemeChoices { get; }

    public IReadOnlyList<Choice> LanguageChoices { get; }

    public IReadOnlyList<Choice> ProviderChoices { get; }

    public IReadOnlyList<Choice> TrayModeChoices { get; }

    public IReadOnlyList<int> TrayCountChoices { get; } = [1, 2, 3, 4, 5];

    public string VersionText => string.Format(Loc.Get("settings.version"), _host.AppVersion);

    public string DataVersion => $"{_host.Countries.CldrVersion} · {_host.Countries.Countries.Count}";

    [ObservableProperty]
    private string _theme;

    [ObservableProperty]
    private string _uiLanguageMode;

    [ObservableProperty]
    private string _preferredProvider = "";

    public bool AutoDetectOnStartup
    {
        get => _host.Settings.AutoDetectOnStartup;
        set
        {
            if (_host.Settings.AutoDetectOnStartup == value)
            {
                return;
            }

            _host.Settings.AutoDetectOnStartup = value;
            _host.Save();
            OnPropertyChanged();
        }
    }

    public bool AutoSwitchEnabled
    {
        get => _host.Settings.AutoSwitchEnabled;
        set
        {
            if (_host.Settings.AutoSwitchEnabled == value)
            {
                return;
            }

            _host.Settings.AutoSwitchEnabled = value;
            _host.Save();
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanAutoSwitchOptions));
        }
    }

    public bool NotifyOnAutoSwitch
    {
        get => _host.Settings.NotifyOnAutoSwitch;
        set
        {
            if (_host.Settings.NotifyOnAutoSwitch == value)
            {
                return;
            }

            _host.Settings.NotifyOnAutoSwitch = value;
            _host.Save();
            OnPropertyChanged();
        }
    }

    [ObservableProperty]
    private string _trayIconMode;

    [ObservableProperty]
    private int _trayFavoriteCount;

    public bool CanPickTrayCount =>
        string.Equals(TrayIconMode, "favorites", StringComparison.OrdinalIgnoreCase);

    partial void OnTrayIconModeChanged(string value)
    {
        _host.Settings.TrayIconMode = value;
        _host.Save();
        OnPropertyChanged(nameof(CanPickTrayCount));
    }

    partial void OnTrayFavoriteCountChanged(int value)
    {
        _host.Settings.TrayFavoriteCount = Math.Clamp(value, 1, 5);
        _host.Save();
    }

    public bool AutoDetectEnabled
    {
        get => _host.Settings.AutoDetectEnabled;
        set
        {
            if (_host.Settings.AutoDetectEnabled == value)
            {
                return;
            }

            _host.Settings.AutoDetectEnabled = value;
            _host.Save();
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanDetect));
            OnPropertyChanged(nameof(CanAutoSwitchOptions));
        }
    }

    public bool AutoSwitchConfirmOnly
    {
        get => _host.Settings.AutoSwitchConfirmOnly;
        set
        {
            if (_host.Settings.AutoSwitchConfirmOnly == value)
            {
                return;
            }

            _host.Settings.AutoSwitchConfirmOnly = value;
            _host.Save();
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanAutoSwitchOptions));
        }
    }

    public bool CanDetect => _host.Settings.AutoDetectEnabled;

    public bool CanAutoSwitchOptions => _host.Settings.AutoDetectEnabled && _host.Settings.AutoSwitchEnabled;

    public bool MinimizeToTray
    {
        get => _host.Settings.MinimizeToTray;
        set
        {
            if (_host.Settings.MinimizeToTray == value)
            {
                return;
            }

            _host.Settings.MinimizeToTray = value;
            _host.Save();
            OnPropertyChanged();
        }
    }

    public bool LaunchOnStartup
    {
        get => _host.Settings.LaunchOnStartup;
        set
        {
            if (_host.Settings.LaunchOnStartup == value)
            {
                return;
            }

            _host.Settings.LaunchOnStartup = value;
            try
            {
                StartupRegistrar.Set(value);
            }
            catch (Exception)
            {
                // the registry write is best effort; the toggle state still reflects intent
            }

            _host.Save();
            OnPropertyChanged();
        }
    }

    partial void OnThemeChanged(string value)
    {
        _host.Settings.Theme = value;
        _host.Save();
        ThemeService.Apply(value);
    }

    partial void OnUiLanguageModeChanged(string value)
    {
        _host.Settings.UiLanguage = value;
        _host.Save();
        Loc.Apply(value);
        OnPropertyChanged(nameof(VersionText));
    }

    partial void OnPreferredProviderChanged(string value)
    {
        _host.Settings.PreferredProvider = string.IsNullOrEmpty(value) ? null : value;
        _host.Save();
    }
}
