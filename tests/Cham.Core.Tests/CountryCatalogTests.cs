using System.Globalization;
using Cham.Core.Data;

namespace Cham.Core.Tests;

public class CountryCatalogTests
{
    private readonly CountryCatalog _catalog = TestData.Countries;

    [Fact]
    public void Loads_the_whole_world()
    {
        Assert.True(_catalog.Countries.Count >= 240, $"only {_catalog.Countries.Count} countries");
    }

    [Fact]
    public void Ordered_by_pinyin()
    {
        var names = _catalog.Ordered.Select(c => c.Pinyin.Full).ToList();
        Assert.Equal(names.OrderBy(n => n, StringComparer.Ordinal), names);
    }

    [Fact]
    public void Japan_has_tokyo_and_japanese()
    {
        var japan = _catalog.Find("JP");
        Assert.NotNull(japan);
        Assert.Equal("日本", japan!.Name.ZhHans);
        Assert.Equal("Japan", japan.Name.En);
        Assert.Equal("riben", japan.Pinyin.Full);
        Assert.Equal("rb", japan.Pinyin.Initials);
        Assert.Equal("JPN", japan.Alpha3);
        Assert.Equal("392", japan.Numeric);

        var zone = Assert.Single(japan.TimeZones);
        Assert.Equal("Asia/Tokyo", zone.Id);
        Assert.Equal("Tokyo Standard Time", zone.WindowsId);

        var language = Assert.Single(japan.Languages, l => l.IsDefault);
        Assert.Equal("ja", language.Tag);
        Assert.True(language.IsOfficial);
        Assert.Equal("日语", language.Name.ZhHans);
    }

    [Theory]
    [InlineData("JP", "日本")]
    [InlineData("CN", "中国")]
    [InlineData("US", "美国")]
    [InlineData("HK", "香港")]
    [InlineData("MO", "澳门")]
    public void Short_names_are_used_for_special_regions(string code, string expected)
    {
        var country = _catalog.Find(code);
        Assert.NotNull(country);
        Assert.Equal(expected, country!.Name.ZhHans);
    }

    [Fact]
    public void Search_matches_pinyin_and_codes()
    {
        Assert.Equal("JP", _catalog.Search("riben").First().Code);
        Assert.Equal("JP", _catalog.Search("RB").First().Code);
        Assert.Equal("JP", _catalog.Search("japan").First().Code);
        Assert.Equal("CN", _catalog.Search("zhongguo").First().Code);
        Assert.Equal("JP", _catalog.Search("JPN").First().Code);
    }

    [Fact]
    public void Search_is_case_insensitive_and_whitespace_tolerant()
    {
        Assert.Equal("JP", _catalog.Search("  Japan  ").First().Code);
        Assert.Empty(_catalog.Search("zzzz-not-a-country"));
    }

    [Fact]
    public void Every_country_has_a_default_zone_that_exists()
    {
        foreach (var country in _catalog.Countries)
        {
            Assert.False(string.IsNullOrWhiteSpace(country.DefaultWindowsTimeZone), country.Code);
            Assert.Contains(country.TimeZones, z => z.Id == country.DefaultTimeZone);
            Assert.Contains(country.TimeZones, z => z.WindowsId == country.DefaultWindowsTimeZone);
        }
    }

    [Fact]
    public void Display_name_follows_the_ui_language()
    {
        var germany = _catalog.Find("DE")!;
        Assert.Equal("德国", germany.DisplayName("zh-Hans"));
        Assert.Equal("Germany", germany.DisplayName("en-US"));
        Assert.Equal("Germany", germany.DisplayName(CultureInfo.InvariantCulture.Name));
    }

    [Fact]
    public void Flag_paths_exist_on_disk()
    {
        var root = System.IO.Path.GetDirectoryName(TestData.Path)!;
        foreach (var country in _catalog.Countries.Take(30))
        {
            foreach (var relative in new[] { country.Flag.Circle, country.Flag.Rect })
            {
                Assert.False(string.IsNullOrWhiteSpace(relative), country.Code);
                Assert.True(File.Exists(System.IO.Path.Combine(root, relative)), $"{country.Code}: {relative}");
            }
        }
    }

    [Fact]
    public void Find_by_iana_prefers_the_primary_zone_owner()
    {
        // Asia/Tokyo is also listed for an Australian research station in tzdata;
        // the primary owner must win.
        Assert.Equal("JP", _catalog.FindByIana("Asia/Tokyo")?.Code);
        Assert.Equal("CN", _catalog.FindByIana("Asia/Shanghai")?.Code);
        Assert.Null(_catalog.FindByIana("Nowhere/Nothing"));

        // Europe/London is the primary zone of several territories; any of the
        // owners is acceptable, but it must be one that treats it as primary.
        var london = _catalog.FindByIana("Europe/London");
        Assert.NotNull(london);
        Assert.Contains(london!.TimeZones, z => z.Id == "Europe/London" && z.IsDefault);
    }
}
