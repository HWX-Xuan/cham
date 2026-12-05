using Cham.Core.Data;
using Cham.Core.Geo;
using Cham.Core.Helper;
using Cham.Core.Models;
using Cham.Core.Storage;
using Cham.Core.SystemIntegration;
using System.IO;

namespace Cham.App.Infrastructure;

/// <summary>Composition root: one place that owns the catalogs, settings and system services.</summary>
public sealed class AppHost
{
    private AppHost()
    {
    }

    public static AppHost Current { get; private set; } = null!;

    public SettingsStore Store { get; private init; } = null!;

    public AppSettings Settings { get; private set; } = new();

    public CountryCatalog Countries { get; private init; } = null!;

    public TimeZoneCatalog Zones { get; private init; } = null!;

    public SystemStateProbe Probe { get; private init; } = null!;

    public SystemSwitcher Switcher { get; private init; } = null!;

    public GeoResolver Geo { get; private init; } = null!;

    public HelperClient Helper { get; private init; } = null!;

    public string DataDirectory { get; private init; } = "";

    public SystemSnapshot Snapshot { get; private set; } = SystemSnapshot.Unknown;

    public string AppVersion { get; private init; } = "0.1.0";

    public static AppHost Initialize()
    {
        var dataDirectory = DataLocator.Resolve();
        var store = new SettingsStore();
        var settings = store.Load();
        var http = GeoResolver.CreateDefaultClient();
        var providers = GeoResolver.CreateDefaultProviders(http);
        if (!string.IsNullOrEmpty(settings.PreferredProvider))
        {
            var preferred = providers.Where(p => p.Id == settings.PreferredProvider).ToList();
            if (preferred.Count > 0)
            {
                providers = preferred;
            }
        }

        var helper = new HelperClient();
        var host = new AppHost
        {
            Store = store,
            Settings = settings,
            Countries = CountryCatalog.Load(dataDirectory),
            Zones = TimeZoneCatalog.Load(dataDirectory),
            Probe = new SystemStateProbe(),
            Geo = new GeoResolver(providers, http),
            Helper = helper,
            Switcher = new SystemSwitcher(new TimeZoneService(helper), new LanguageService()),
            DataDirectory = dataDirectory,
            AppVersion = typeof(AppHost).Assembly.GetName().Version?.ToString(3) ?? "0.1.0",
        };

        Current = host;
        return host;
    }

    public string UiLanguage => Settings.UiLanguage;

    /// <summary>Raised after settings were written, so the tray can rebuild itself.</summary>
    public event EventHandler? SettingsSaved;

    /// <summary>Persists settings; a read-only or full profile must not break the app.</summary>
    public void Save()
    {
        try
        {
            Store.Save(Settings);
            SettingsSaved?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            DiagnosticsLog.Write("SETTINGS: save failed: " + ex.Message);
        }
    }

    public async Task RefreshSnapshotAsync(CancellationToken cancellationToken = default)
    {
        Snapshot = await Probe.ReadAsync(cancellationToken).ConfigureAwait(false);
    }
}

public static class DataLocator
{
    /// <summary>Finds the <c>data</c> folder both in a build output and in a source checkout.</summary>
    public static string Resolve()
    {
        var candidates = new List<string>();
        var baseDir = AppContext.BaseDirectory;
        candidates.Add(Path.Combine(baseDir, "data"));
        var directory = new DirectoryInfo(baseDir);
        for (var i = 0; i < 6 && directory is not null; i++)
        {
            candidates.Add(Path.Combine(directory.FullName, "data"));
            directory = directory.Parent;
        }

        foreach (var candidate in candidates)
        {
            if (File.Exists(Path.Combine(candidate, "countries.json")))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException(
            "Cham data files (countries.json, windows-zones.json) were not found next to the executable or in a parent folder.");
    }
}
