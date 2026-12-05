using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using Cham.App.Infrastructure;
using Cham.Core.Geo;
using Cham.Core.Models;
using Cham.Core.SystemIntegration;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cham.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private readonly AppHost _host;
    private readonly AutoSwitchPolicy _autoPolicy = new();
    private bool _suppressSelectionRefresh;

    private bool _loadingDetails;

    public MainViewModel(AppHost host)
    {
        _host = host;
        CountriesView = CollectionViewSource.GetDefaultView(Countries);
        CountriesView.Filter = FilterCountry;

        Loc.LanguageChanged += OnLanguageChanged;
        ThemeService.Changed += OnThemeChanged;
        DetectionTitle = Loc.Get("detect.title");
        DetectionDetail = Loc.Get("detect.idle");
        ReloadCountries();
        UpdateCurrentState();
    }

    /// <summary>Set by the view: opens the settings window.</summary>
    public Action? SettingsRequested { get; set; }

    /// <summary>Set by the view: asks for a manual IP (null when cancelled).</summary>
    public Func<string?>? IpPrompt { get; set; }

    /// <summary>Set by the view: shows a tray toast.</summary>
    public Action<string, string, bool>? ToastRequested { get; set; }

    public ObservableCollection<CountryItemViewModel> Countries { get; } = [];

    public ICollectionView CountriesView { get; }

    public ObservableCollection<ZoneItem> TimeZones { get; } = [];

    public ObservableCollection<LanguageItem> Languages { get; } = [];

    public ObservableCollection<CountryItemViewModel> DetectionCandidates { get; } = [];

    [ObservableProperty]
    private string searchText = "";

    [ObservableProperty]
    private bool favoritesOnly;

    [ObservableProperty]
    private CountryItemViewModel? selected;

    [ObservableProperty]
    private ZoneItem? selectedZone;

    [ObservableProperty]
    private LanguageItem? selectedLanguage;

    [ObservableProperty]
    private bool setUiLanguage;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private string busyText = "";

    /// <summary>Blocking startup overlay; manual detections only use the status bar.</summary>
    [ObservableProperty]
    private bool showDetectOverlay;

    [ObservableProperty]
    private bool statusIsError;

    [ObservableProperty]
    private bool hasSelection;

    [ObservableProperty]
    private string selectedName = "";

    [ObservableProperty]
    private string selectedSubtitle = "";

    [ObservableProperty]
    private ImageSource? selectedFlag;

    [ObservableProperty]
    private string selectedMeta = "";

    [ObservableProperty]
    private string currentText = "";

    [ObservableProperty]
    private ImageSource? currentFlag;

    [ObservableProperty]
    private bool isAdministrator;

    [ObservableProperty]
    private string manualIp = "";

    [ObservableProperty]
    private bool hasDetection;

    [ObservableProperty]
    private string detectionTitle = "";

    [ObservableProperty]
    private string detectionDetail = "";

    [ObservableProperty]
    private bool detectionFailed;

    private string _statusKey = "status.ready";

    private object[] _statusArgs = [];

    public string StatusText => _statusArgs.Length == 0
        ? Loc.Get(_statusKey)
        : Loc.Format(_statusKey, _statusArgs);

    public string FilterAllLabel => Loc.Get("filter.all");

    public bool MinimizeToTray => _host.Settings.MinimizeToTray;

    public string FavoriteButtonText => Selected?.IsFavorite == true
        ? Loc.Get("action.removeFavorite")
        : Loc.Get("action.addFavorite");

    public string SelectedTimeZoneHint => SelectedZone?.Offset ?? "";

    public string SelectedZoneDetail => SelectedZone?.Detail ?? "";

    public string SelectedLanguageDetail => SelectedLanguage?.Detail ?? "";

    public bool AutoSwitchEnabled => _host.Settings.AutoSwitchEnabled;

    public string FilterFavoritesLabel => Loc.Get("filter.favorites");

    public bool IsAllFilter => !FavoritesOnly;

    /// <summary>Number of pinned favourites; used to enable the reorder menu.</summary>
    public int FavoriteCount => _host.Settings.Favorites.Count;

    public string EmptyListText => FavoritesOnly ? Loc.Get("nav.noFavorites") : Loc.Get("nav.noMatch");

    public bool IsListEmpty => CountriesView.IsEmpty;

    public string DataVersionText => $"{_host.Countries.CldrVersion} · {_host.Countries.Countries.Count}";
    public string AppVersionText => $"v{_host.AppVersion}.";

    public string DetectLabel => Loc.Get("action.detect");

    public string FavoriteLabel => Selected?.IsFavorite == true
        ? Loc.Get("action.removeFavorite")
        : Loc.Get("action.addFavorite");

    public string AdminHint => IsAdministrator ? Loc.Get("label.admin") : Loc.Get("label.notAdmin");

    public bool ShowAdminHint => true;

    private void SetStatus(string key, params object[] args)
    {
        _statusKey = key;
        _statusArgs = args;
        OnPropertyChanged(nameof(StatusText));
    }

    public void ReloadCountries()
    {
        var favorites = new HashSet<string>(_host.Settings.Favorites, StringComparer.OrdinalIgnoreCase);
        var selectedCode = Selected?.Code;
        _suppressSelectionRefresh = true;
        Countries.Clear();
        foreach (var country in _host.Countries.Ordered)
        {
            Countries.Add(new CountryItemViewModel(country, _host.Zones, favorites.Contains(country.Code)));
        }

        if (selectedCode is not null)
        {
            Selected = Countries.FirstOrDefault(c => string.Equals(c.Code, selectedCode, StringComparison.OrdinalIgnoreCase));
        }

        _suppressSelectionRefresh = false;
        RefreshFavoriteRanks();
        ApplyFavoriteSort();
        CountriesView.Refresh();
        OnPropertyChanged(nameof(IsListEmpty));
        OnPropertyChanged(nameof(FilterAllLabel));
        OnPropertyChanged(nameof(FilterFavoritesLabel));
        OnPropertyChanged(nameof(EmptyListText));
        OnPropertyChanged(nameof(AppVersionText));
        if (Selected is not null)
        {
            LoadDetails(Selected);
        }
    }

    private bool FilterCountry(object item)
    {
        if (item is not CountryItemViewModel row)
        {
            return false;
        }

        if (FavoritesOnly && !row.IsFavorite)
        {
            return false;
        }

        return Matches(row, SearchText);
    }

    private static bool Matches(CountryItemViewModel row, string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return true;
        }

        var term = query.Trim();
        var country = row.Country;
        foreach (var candidate in new[]
                 {
                     country.Code, country.Alpha3, country.Name.ZhHans, country.Name.En, country.Name.Native,
                     country.Pinyin.Full, country.Pinyin.Initials, country.DefaultTimeZone, country.DefaultLanguage,
                 })
        {
            if (!string.IsNullOrEmpty(candidate)
                && candidate.Contains(term, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    partial void OnSearchTextChanged(string value)
    {
        OnPropertyChanged(nameof(EmptyListText));
        CountriesView.Refresh();
        OnPropertyChanged(nameof(IsListEmpty));
    }

    partial void OnFavoritesOnlyChanged(bool value)
    {
        RefreshFavoriteRanks();
        ApplyFavoriteSort();
        CountriesView.Refresh();
        OnPropertyChanged(nameof(IsListEmpty));
        OnPropertyChanged(nameof(IsAllFilter));
        OnPropertyChanged(nameof(EmptyListText));
    }

    partial void OnSelectedChanged(CountryItemViewModel? value)
    {
        // The startup lookup must never block picking a country.
        ShowDetectOverlay = false;

        if (_suppressSelectionRefresh)
        {
            return;
        }

        LoadDetails(value);
    }

    partial void OnSelectedLanguageChanged(LanguageItem? value)
    {
        OnPropertyChanged(nameof(FavoriteLabel));
        OnPropertyChanged(nameof(SelectedLanguageDetail));

        if (_loadingDetails || Selected is null)
        {
            return;
        }

        SetUiLanguage = !string.IsNullOrWhiteSpace(value?.Tag)
                        && !_host.Settings.DisabledSwitchLanguages.Contains(value!.Tag, StringComparer.OrdinalIgnoreCase);

        // "Don't switch" is remembered per country, the way the Android build does it.
        var skip = string.IsNullOrWhiteSpace(value?.Tag);
        var codes = _host.Settings.SkipLanguage;
        codes.RemoveAll(c => string.Equals(c, Selected.Code, StringComparison.OrdinalIgnoreCase));
        if (skip)
        {
            codes.Add(Selected.Code);
        }

        _host.Save();
    }

    partial void OnSetUiLanguageChanged(bool value)
    {
        if (_loadingDetails)
        {
            return;
        }

        var tag = SelectedLanguage?.Option.Tag;
        if (string.IsNullOrWhiteSpace(tag))
        {
            return;
        }

        var codes = _host.Settings.DisabledSwitchLanguages;
        var listed = codes.Contains(tag, StringComparer.OrdinalIgnoreCase);
        if (value && listed)
        {
            codes.RemoveAll(c => string.Equals(c, tag, StringComparison.OrdinalIgnoreCase));
        }
        else if (!value && !listed)
        {
            codes.Add(tag);
        }

        _host.Save();
    }

    partial void OnSelectedZoneChanged(ZoneItem? value)
    {
        OnPropertyChanged(nameof(SelectedTimeZoneHint));
        OnPropertyChanged(nameof(SelectedZoneDetail));
    }

    /// <summary>The "don't switch" choice: an empty tag makes the switcher skip the language.</summary>
    private static LanguageItem CreateSkipLanguageItem() => new(new LanguageOption
    {
        Tag = "",
        Name = new LocalizedName { En = Loc.Get("language.skip"), ZhHans = Loc.Get("language.skip") },
    });

    private void LoadDetails(CountryItemViewModel? item)
    {
        _loadingDetails = true;
        TimeZones.Clear();
        Languages.Clear();
        SelectedZone = null;
        SelectedLanguage = null;
        SetUiLanguage = false;

        if (item is null)
        {
            HasSelection = false;
            SelectedName = "";
            SelectedSubtitle = "";
            SelectedFlag = null;
            SelectedMeta = "";
            _loadingDetails = false;
            return;
        }

        HasSelection = true;
        SelectedName = item.DisplayName;
        SelectedSubtitle = $"{item.Country.Name.Native} · {item.Country.Code} / {item.Country.Alpha3}";
        SelectedFlag = item.FlagRect;
        SelectedMeta = Loc.Format("label.zoneCount", item.Country.TimeZones.Count);

        foreach (var zone in item.Country.TimeZones)
        {
            TimeZones.Add(new ZoneItem(zone));
        }

        var official = item.Country.Languages.Where(l => l.IsOfficial).ToList();
        if (official.Count == 0)
        {
            official = item.Country.Languages.Where(l => l.IsDefault).ToList();
        }

        foreach (var language in official)
        {
            Languages.Add(new LanguageItem(language));
        }

        var skipItem = CreateSkipLanguageItem();
        Languages.Add(skipItem);

        SelectedZone = TimeZones.FirstOrDefault(z => z.IsDefault) ?? TimeZones.FirstOrDefault();
        var skipLanguage = _host.Settings.SkipLanguage.Contains(item.Code, StringComparer.OrdinalIgnoreCase);
        SelectedLanguage = skipLanguage
            ? skipItem
            : Languages.FirstOrDefault(l => l.Option.IsDefault) ?? Languages.FirstOrDefault();
        var languageTag = SelectedLanguage?.Option.Tag ?? "";
        SetUiLanguage = languageTag.Length > 0
                        && !_host.Settings.DisabledSwitchLanguages.Contains(languageTag, StringComparer.OrdinalIgnoreCase);
        _loadingDetails = false;
        OnPropertyChanged(nameof(FavoriteLabel));
        OnPropertyChanged(nameof(FavoriteButtonText));
        OnPropertyChanged(nameof(SelectedTimeZoneHint));
    }

    public void UpdateCurrentState()
    {
        var snapshot = _host.Snapshot;
        IsAdministrator = snapshot.IsAdministrator;
        var iana = _host.Zones.IanaForWindows(snapshot.TimeZoneId) ?? snapshot.TimeZoneId;
        var country = _host.Countries.FindByWindowsZone(snapshot.TimeZoneId)
                      ?? _host.Countries.FindByIana(iana);
        CurrentFlag = country is null ? null : FlagImage.Load(country.Flag.Circle, 48);
        CurrentText = $"{snapshot.TimeZoneId} · {snapshot.UiLanguage}";
        OnPropertyChanged(nameof(AdminHint));
        OnPropertyChanged(nameof(ShowAdminHint));
        OnPropertyChanged(nameof(CurrentCountryCode));
    }

    public string? CurrentCountryCode =>
        _host.Countries.FindByWindowsZone(_host.Snapshot.TimeZoneId)?.Code;

    [RelayCommand]
    private void OpenSettings() => SettingsRequested?.Invoke();

    [RelayCommand]
    private void ShowAll() => FavoritesOnly = false;

    [RelayCommand]
    private void ShowFavorites() => FavoritesOnly = true;

    [RelayCommand]
    public void ToggleFavorite()
    {
        if (Selected is null)
        {
            return;
        }

        Selected.IsFavorite = !Selected.IsFavorite;
        var favorites = _host.Settings.Favorites;
        favorites.RemoveAll(c => string.Equals(c, Selected.Code, StringComparison.OrdinalIgnoreCase));
        if (Selected.IsFavorite)
        {
            favorites.Add(Selected.Code);
        }

        _host.Save();
        RefreshFavoriteRanks();
        ApplyFavoriteSort();
        CountriesView.Refresh();
        OnPropertyChanged(nameof(FavoriteLabel));
        OnPropertyChanged(nameof(FavoriteButtonText));
        OnPropertyChanged(nameof(IsListEmpty));
        OnPropertyChanged(nameof(FavoriteCount));
    }

    [RelayCommand]
    private async Task DetectAsync()
    {
        await DetectCoreAsync(null);
    }

    [RelayCommand]
    private async Task ManualDetectAsync()
    {
        var input = IpPrompt?.Invoke() ?? ManualIp;
        if (string.IsNullOrWhiteSpace(input))
        {
            return;
        }

        if (!IpText.TryNormalize(input, out var ip))
        {
            StatusIsError = true;
            SetStatus("error.invalidIp");
            return;
        }

        ManualIp = ip ?? "";
        await DetectCoreAsync(ip);
    }

    private async Task DetectCoreAsync(string? ip)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        BusyText = Loc.Get("status.detecting");
        StatusIsError = false;
        SetStatus("status.detecting");
        DetectionCandidates.Clear();
        HasDetection = false;

        try
        {
            var consensus = await _host.Geo.ResolveAsync(ip);
            DetectionFailed = consensus.Status == ConsensusStatus.Failed;
            HasDetection = true;

            foreach (var code in consensus.CandidateCountries)
            {
                var row = Countries.FirstOrDefault(c => string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase));
                if (row is not null)
                {
                    DetectionCandidates.Add(row);
                }
            }

            var winner = DetectionCandidates.FirstOrDefault();
            var place = consensus.Results.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.City))
                        ?? consensus.Results.FirstOrDefault();

            switch (consensus.Status)
            {
                case ConsensusStatus.Unanimous:
                    DetectionTitle = Loc.Format("label.consensus", consensus.Results.Count);
                    DetectionDetail = BuildPlace(place);
                    StatusIsError = false;
                    SetStatus("status.ready");
                    if (winner is not null)
                    {
                        SelectCountry(winner);
                        _host.Settings.LastDetectedCountry = winner.Code;
                        _host.Save();
                        await MaybeAutoSwitchAsync(winner);
                    }

                    break;

                case ConsensusStatus.Conflict:
                    DetectionTitle = Loc.Get("label.conflict") + $" ({consensus.Results.Count})";
                    DetectionDetail = BuildPlace(place);
                    StatusIsError = false;
                    SetStatus("status.ready");
                    if (winner is not null)
                    {
                        SelectCountry(winner);
                    }

                    break;

                default:
                    DetectionTitle = Loc.Get("detect.failed");
                    DetectionDetail = Loc.Get("error.geoFailed");
                    StatusIsError = true;
                    SetStatus("error.geoFailed");
                    break;
            }
        }
        catch (OperationCanceledException)
        {
            SetStatus("error.geoFailed");
            StatusIsError = true;
        }
        finally
        {
            IsBusy = false;
            ShowDetectOverlay = false;
            BusyText = "";
        }
    }

    private static string BuildPlace(GeoResult? result)
    {
        if (result is null)
        {
            return "";
        }

        var parts = new[] { result.City, result.Region, result.CountryCode }.Where(s => !string.IsNullOrWhiteSpace(s));
        var place = string.Join(" · ", parts);
        return string.IsNullOrWhiteSpace(place) ? result.Provider : $"{place}   ({result.Provider})";
    }

    /// <summary>Picks the tab the user most likely wants on launch.</summary>
    public void ApplyStartupFilter() => FavoritesOnly = _host.Settings.Favorites.Count > 0;

    /// <summary>Startup: read the machine state, then optionally locate the IP.</summary>
    public async Task InitializeAsync()
    {
        // Favourites are the default view once the user has some; a first-run list of
        // nothing would look broken, so fall back to "all".
        ApplyStartupFilter();

        try
        {
            await _host.RefreshSnapshotAsync();
            UpdateCurrentState();
        }
        catch (Exception)
        {
            IsAdministrator = SystemStateProbe.IsElevated();
        }

        if (_host.Settings.AutoDetectEnabled && _host.Settings.AutoDetectOnStartup)
        {
            ShowDetectOverlay = true;
            await DetectCoreAsync(null);
        }
    }

    public void SelectCountry(CountryItemViewModel item)
    {
        ShowDetectOverlay = false;
        _suppressSelectionRefresh = true;
        Selected = item;
        _suppressSelectionRefresh = false;
        LoadDetails(item);
    }

    [RelayCommand]
    private Task UseCandidateAsync(CountryItemViewModel? item)
    {
        if (item is null)
        {
            return Task.CompletedTask;
        }

        SelectCountry(item);
        return Task.CompletedTask;
    }

    public Task DetectNowAsync() => DetectCoreAsync(null);

    [RelayCommand]
    public async Task ApplyAsync()
    {
        if (Selected is null || SelectedZone is null)
        {
            return;
        }

        await ApplyInternalAsync(Selected, SelectedZone.Option, SelectedLanguage?.Option, SetUiLanguage, automatic: false);
    }

    /// <summary>Tray and quick-switch entry point: apply a country by its ISO code.</summary>
    public async Task SwitchToCodeAsync(string code)
    {
        var row = Countries.FirstOrDefault(c => string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase));
        if (row is null)
        {
            return;
        }

        SelectCountry(row);
        if (SelectedZone is null)
        {
            return;
        }

        await ApplyInternalAsync(row, SelectedZone.Option, SelectedLanguage?.Option, SetUiLanguage, automatic: false);
    }

    /// <summary>Relaunches the app elevated; the time zone write needs it.</summary>
    [RelayCommand]
    private void MoveUp(object? parameter) => MoveFavorite(parameter as CountryItemViewModel, -1);

    [RelayCommand]
    private void MoveDown(object? parameter) => MoveFavorite(parameter as CountryItemViewModel, 1);

    [RelayCommand]
    private void RestartElevated()
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe))
            {
                return;
            }

            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, Verb = "runas" });
        }
        catch (Exception ex)
        {
            Debug.WriteLine("elevate failed: " + ex.Message);
            return;
        }

        Application.Current.Shutdown();
    }

    /// <summary>The red-ish banner that tells people to run elevated.</summary>
    public bool ShowElevationHint => !IsAdministrator;

    partial void OnIsAdministratorChanged(bool value) => OnPropertyChanged(nameof(ShowElevationHint));

    private async Task ApplyInternalAsync(
        CountryItemViewModel item,
        TimeZoneOption zone,
        LanguageOption? language,
        bool setUiLanguage,
        bool automatic)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        BusyText = Loc.Get("status.applying");
        StatusIsError = false;
        SetStatus("status.applying");

        try
        {
            var result = await _host.Switcher.ApplyAsync(
                zone,
                language,
                item.Code,
                setUiLanguage,
                _host.Snapshot.InstalledLanguages);

            await _host.RefreshSnapshotAsync();
            UpdateCurrentState();

            if (result.Success)
            {
                StatusIsError = false;
                SetStatus(automatic ? "status.autoSwitched" : "status.applied", item.DisplayName);
                if (result.RestartRequired)
                {
                    ToastRequested?.Invoke(Loc.Get("app.name"),
                        Loc.Format("toast.applied", item.DisplayName) + " — " + Loc.Get("label.langRestart"), true);
                }
                else
                {
                    ToastRequested?.Invoke(Loc.Get("app.name"), Loc.Format("toast.applied", item.DisplayName), true);
                }

                if (automatic)
                {
                    _host.Settings.LastAutoSwitchUtc = DateTimeOffset.UtcNow;
                    _host.Settings.LastDetectedCountry = item.Code;
                    _host.Save();
                }
            }
            else
            {
                StatusIsError = true;
                var failed = !result.TimeZone.Success ? result.TimeZone : result.Language;
                SetStatus("status.partial");
                ToastRequested?.Invoke(
                    Loc.Get("app.name"),
                    string.Format(Loc.Get("toast.failed"), Describe(failed)),
                    false);
            }
        }
        catch (Exception ex)
        {
            StatusIsError = true;
            SetStatus("error.applyFailed");
            ToastRequested?.Invoke(Loc.Get("app.name"), ex.Message, false);
        }
        finally
        {
            IsBusy = false;
            ShowDetectOverlay = false;
            BusyText = "";
        }
    }

    /// <summary>Maps country codes to their position in the favourites list.</summary>
    private void RefreshFavoriteRanks()
    {
        var rank = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < _host.Settings.Favorites.Count; i++)
        {
            rank[_host.Settings.Favorites[i]] = i;
        }

        foreach (var row in Countries)
        {
            row.FavoriteRank = rank.TryGetValue(row.Code, out var index) ? index : int.MaxValue;
            row.ShowReorder = FavoritesOnly && row.FavoriteRank != int.MaxValue;
        }
    }

    private void ApplyFavoriteSort()
    {
        using (CountriesView.DeferRefresh())
        {
            CountriesView.SortDescriptions.Clear();
            if (FavoritesOnly)
            {
                CountriesView.SortDescriptions.Add(
                    new SortDescription(nameof(CountryItemViewModel.FavoriteRank), ListSortDirection.Ascending));
            }
        }
    }

    /// <summary>Moves the selected favourite up (-1) or down (+1) and persists the order.</summary>
    public void MoveFavorite(int delta) => MoveFavorite(Selected, delta);

    public void MoveFavorite(CountryItemViewModel? item, int delta)
    {
        if (item is null || !item.IsFavorite)
        {
            return;
        }

        var favorites = _host.Settings.Favorites;
        var index = favorites.FindIndex(c => string.Equals(c, item.Code, StringComparison.OrdinalIgnoreCase));
        var target = index + delta;
        if (index < 0 || target < 0 || target >= favorites.Count)
        {
            return;
        }

        (favorites[index], favorites[target]) = (favorites[target], favorites[index]);
        _host.Save();
        RefreshFavoriteRanks();
        ApplyFavoriteSort();
        CountriesView.Refresh();
        SelectCountry(item);
    }

    private async Task MaybeAutoSwitchAsync(CountryItemViewModel winner)
    {
        var settings = _host.Settings;
        if (!settings.AutoDetectEnabled || !settings.AutoSwitchEnabled)
        {
            return;
        }

        if (!_autoPolicy.ShouldSwitch(winner.Code, CurrentCountryCode, settings, DateTimeOffset.UtcNow, out _))
        {
            return;
        }

        if (settings.AutoSwitchConfirmOnly)
        {
            // Remember the detection so the cooldown applies and the notification is not repeated.
            settings.LastDetectedCountry = winner.Code;
            settings.LastAutoSwitchUtc = DateTimeOffset.UtcNow;
            _host.Save();
            SelectCountry(winner);
            SetStatus("status.confirmSwitch");
            ToastRequested?.Invoke(
                Loc.Get("app.name"),
                string.Format(Loc.Get("toast.detected"), winner.DisplayName),
                true);
            return;
        }

        var zone = winner.Country.TimeZones.FirstOrDefault(z => z.IsDefault) ?? winner.Country.TimeZones.FirstOrDefault();
        if (zone is null)
        {
            return;
        }

        if (IsBusy)
        {
            return;
        }

        var language = winner.Country.Languages.FirstOrDefault(l => l.IsDefault)
                       ?? winner.Country.Languages.FirstOrDefault(l => l.IsOfficial);
        await ApplyInternalAsync(winner, zone, language, setUiLanguage: false, automatic: true);
    }

    private static string Describe(WriteOutcome outcome)
    {
        var text = Loc.Get(outcome.ErrorKey ?? "error.unknown");
        if (!string.IsNullOrWhiteSpace(outcome.Detail))
        {
            var detail = outcome.Detail.Trim();
            if (detail.Length > 180)
            {
                detail = detail[..180] + "…";
            }

            return $"{text} ({detail})";
        }

        return text;
    }

    [RelayCommand]
    public void ToggleTheme()
    {
        var next = ThemeService.IsDark ? "light" : "dark";
        _host.Settings.Theme = next;
        _host.Save();
        ThemeService.Apply(next);
        OnPropertyChanged(nameof(ThemeGlyph));
    }

    [RelayCommand]
    public void ToggleLanguage()
    {
        var next = string.Equals(Loc.Inst.Language, "zh-Hans", StringComparison.OrdinalIgnoreCase) ? "en" : "zh-Hans";
        _host.Settings.UiLanguage = next;
        _host.Save();
        Loc.Apply(next);
    }

    public string ThemeGlyph => ThemeService.IsDark ? "WeatherMoon24" : "WeatherSunny24";

    public string LanguageBadge => string.Equals(Loc.Inst.Language, "zh-Hans", StringComparison.OrdinalIgnoreCase) ? "EN" : "中";

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(ThemeGlyph));
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(FilterAllLabel));
        OnPropertyChanged(nameof(FilterFavoritesLabel));
        OnPropertyChanged(nameof(EmptyListText));
        OnPropertyChanged(nameof(DetectLabel));
        OnPropertyChanged(nameof(FavoriteLabel));
        OnPropertyChanged(nameof(AdminHint));
        OnPropertyChanged(nameof(LanguageBadge));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(SelectedName));
        OnPropertyChanged(nameof(SelectedSubtitle));
        if (Selected is not null)
        {
            SelectedName = Selected.DisplayName;
            SelectedSubtitle = $"{Selected.Country.Name.Native} · {Selected.Country.Code} / {Selected.Country.Alpha3}";
        }

        if (HasDetection)
        {
            DetectionDetail = DetectionDetail;
        }
    }
}
