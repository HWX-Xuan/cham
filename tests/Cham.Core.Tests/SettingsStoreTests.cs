using Cham.Core.Models;
using Cham.Core.Storage;

namespace Cham.Core.Tests;

public class SettingsStoreTests
{
    private static string TempFile() =>
        System.IO.Path.Combine(System.IO.Path.GetTempPath(), "cham-tests", Guid.NewGuid().ToString("N"), "settings.json");

    [Fact]
    public void Saving_and_loading_round_trips_every_field()
    {
        var path = TempFile();
        var store = new SettingsStore(path);
        var settings = new AppSettings
        {
            UiLanguage = "en",
            Theme = "dark",
            AutoDetectOnStartup = true,
            AutoSwitchEnabled = true,
            NotifyOnAutoSwitch = false,
            LaunchOnStartup = true,
            MinimizeToTray = false,
            PreferredProvider = "ipwho.is",
            LastDetectedCountry = "JP",
            LastAutoSwitchUtc = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero),
        };
        settings.Favorites.Add("JP");
        settings.Favorites.Add("DE");

        store.Save(settings);

        var loaded = new SettingsStore(path).Load();
        Assert.Equal("en", loaded.UiLanguage);
        Assert.Equal("dark", loaded.Theme);
        Assert.True(loaded.AutoDetectOnStartup);
        Assert.True(loaded.AutoSwitchEnabled);
        Assert.False(loaded.NotifyOnAutoSwitch);
        Assert.True(loaded.LaunchOnStartup);
        Assert.False(loaded.MinimizeToTray);
        Assert.Equal("ipwho.is", loaded.PreferredProvider);
        Assert.Equal("JP", loaded.LastDetectedCountry);
        Assert.Equal(["JP", "DE"], loaded.Favorites);
    }

    [Fact]
    public void Missing_file_yields_defaults()
    {
        var loaded = new SettingsStore(TempFile()).Load();
        Assert.Equal("auto", loaded.UiLanguage);
        Assert.True(loaded.MinimizeToTray);
        Assert.False(loaded.AutoSwitchEnabled);
        Assert.Empty(loaded.Favorites);
    }

    [Fact]
    public void Corrupt_file_is_quarantined_and_defaults_are_used()
    {
        var path = TempFile();
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "{ this is not json");

        var loaded = new SettingsStore(path).Load();

        Assert.Equal("auto", loaded.UiLanguage);
        Assert.False(File.Exists(path));
        Assert.True(File.Exists(path + ".broken"));
    }

    [Fact]
    public void Clone_is_independent_of_the_original()
    {
        var settings = new AppSettings { Favorites = ["JP"] };
        var clone = settings.Clone();
        clone.Favorites.Add("KR");
        Assert.Single(settings.Favorites);
        Assert.Equal(2, clone.Favorites.Count);
    }
}
