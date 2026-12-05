using Cham.Core.Data;

namespace Cham.Core.Tests;

public class TimeZoneCatalogTests
{
    private readonly TimeZoneCatalog _zones = TestData.Zones;

    [Fact]
    public void Windows_ids_are_unique_and_sorted()
    {
        Assert.True(_zones.WindowsIds.Count > 100);
        Assert.Equal(_zones.WindowsIds.Distinct(StringComparer.OrdinalIgnoreCase).Count(), _zones.WindowsIds.Count);
        Assert.Equal(_zones.WindowsIds.OrderBy(s => s, StringComparer.Ordinal), _zones.WindowsIds);
    }

    [Theory]
    [InlineData("Asia/Tokyo", "Tokyo Standard Time")]
    [InlineData("Asia/Shanghai", "China Standard Time")]
    [InlineData("Asia/Kolkata", "India Standard Time")]
    [InlineData("Europe/London", "GMT Standard Time")]
    [InlineData("America/New_York", "Eastern Standard Time")]
    public void Iana_maps_to_windows(string iana, string windows)
    {
        Assert.Equal(windows, _zones.FindByIana(iana)?.WindowsId);
    }

    [Theory]
    [InlineData("Asia/Calcutta", "Asia/Kolkata")]
    [InlineData("Europe/Kiev", "Europe/Kyiv")]
    public void Legacy_iana_names_are_canonicalized(string legacy, string canonical)
    {
        Assert.Equal(canonical, _zones.Canonicalize(legacy));
        Assert.Equal(canonical, _zones.FindByIana(legacy)?.Iana);
    }

    [Fact]
    public void Windows_lookup_also_accepts_legacy_ids()
    {
        var ukraine = _zones.FindByWindowsId("FLE Standard Time");
        Assert.NotNull(ukraine);
        Assert.Equal("Europe/Kyiv", ukraine!.Iana);

        if (!string.IsNullOrEmpty(ukraine.LegacyWindowsId))
        {
            var legacy = _zones.FindByWindowsId(ukraine.LegacyWindowsId);
            Assert.NotNull(legacy);
            Assert.Equal("Europe/Kyiv", legacy!.Iana);
        }

        Assert.Null(_zones.FindByWindowsId(null));
        Assert.Null(_zones.FindByWindowsId("  "));
        Assert.Null(_zones.FindByWindowsId("Not A Real Zone"));
    }

    [Fact]
    public void Every_windows_zone_round_trips()
    {
        foreach (var id in _zones.WindowsIds)
        {
            var entry = _zones.FindByWindowsId(id);
            Assert.NotNull(entry);
            Assert.Equal(id, entry!.WindowsId);
            Assert.False(string.IsNullOrWhiteSpace(entry.Iana));
            Assert.NotNull(_zones.FindByIana(entry.Iana));
        }
    }

    [Fact]
    public void Offset_lookup_returns_a_span_on_windows()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        Assert.NotNull(TimeZoneCatalog.OffsetOf("Tokyo Standard Time"));
        Assert.Null(TimeZoneCatalog.OffsetOf("Nowhere Standard Time"));
    }
}
