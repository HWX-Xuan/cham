using System.Text.Json.Serialization;

namespace Cham.Core.Models;

/// <summary>Raw payload of <c>data/countries.json</c>.</summary>
public sealed class CountryDataset
{
    public int Version { get; init; }

    public string CldrVersion { get; init; } = "";

    public int CountryCount { get; init; }

    public List<Country> Countries { get; init; } = [];
}

public sealed class Country
{
    public string Code { get; init; } = "";

    public string Alpha3 { get; init; } = "";

    public string Numeric { get; init; } = "";

    public CountryName Name { get; init; } = new();

    public Pinyin Pinyin { get; init; } = new();

    public string DefaultTimeZone { get; init; } = "";

    public string DefaultWindowsTimeZone { get; init; } = "";

    public string DefaultLanguage { get; init; } = "";

    public List<TimeZoneOption> TimeZones { get; init; } = [];

    public List<LanguageOption> Languages { get; init; } = [];

    public FlagPaths Flag { get; init; } = new();

    /// <summary>Name in a UI language, falling back to English then Chinese.</summary>
    public string DisplayName(string uiLanguage)
    {
        if (uiLanguage.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
        {
            return string.IsNullOrEmpty(Name.ZhHans) ? Name.En : Name.ZhHans;
        }

        return string.IsNullOrEmpty(Name.En) ? Name.ZhHans : Name.En;
    }

    /// <summary>Name shown as the secondary line: native script unless identical to the display name.</summary>
    public string Subtitle(string uiLanguage)
    {
        var display = DisplayName(uiLanguage);
        var native = Name.Native;
        return string.Equals(native, display, StringComparison.OrdinalIgnoreCase) ? Name.En : native;
    }
}

public sealed class CountryName
{
    [JsonPropertyName("zh-Hans")]
    public string ZhHans { get; init; } = "";

    public string En { get; init; } = "";

    public string Native { get; init; } = "";

    public string NativeLanguage { get; init; } = "";
}

public sealed class Pinyin
{
    public string Full { get; init; } = "";

    public string Initials { get; init; } = "";
}

public sealed class TimeZoneOption
{
    /// <summary>IANA zone id, e.g. <c>Asia/Shanghai</c>.</summary>
    public string Id { get; init; } = "";

    /// <summary>Windows zone id used by <c>tzutil</c>, e.g. <c>China Standard Time</c>.</summary>
    public string WindowsId { get; init; } = "";

    /// <summary>Older Windows id for builds that predate a rename (Windows 10 1809).</summary>
    public string? LegacyWindowsId { get; init; }

    public bool IsDefault { get; init; }
}

public sealed class LanguageOption
{
    /// <summary>BCP-47 tag as reported by CLDR, e.g. <c>zh-Hans</c>, <c>ja</c>, <c>pt-BR</c>.</summary>
    public string Tag { get; init; } = "";

    public LocalizedName Name { get; init; } = new();

    public bool IsDefault { get; init; }

    public bool IsOfficial { get; init; }

    public double PopulationPercent { get; init; }
}

public sealed class LocalizedName
{
    public string En { get; init; } = "";

    [JsonPropertyName("zh-Hans")]
    public string ZhHans { get; init; } = "";

    public string Display(string uiLanguage) =>
        uiLanguage.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
            ? (string.IsNullOrEmpty(ZhHans) ? En : ZhHans)
            : (string.IsNullOrEmpty(En) ? ZhHans : En);
}

public sealed class FlagPaths
{
    public string Circle { get; init; } = "";

    public string Rect { get; init; } = "";
}

public sealed class ZoneDataset
{
    public int Version { get; init; }

    public string CldrVersion { get; init; } = "";

    public List<ZoneEntry> Zones { get; init; } = [];

    /// <summary>Deprecated IANA alias → canonical id (Europe/Kiev → Europe/Kyiv).</summary>
    public Dictionary<string, string> Aliases { get; init; } = [];

    /// <summary>Representative IANA id for each Windows zone id.</summary>
    public List<ZoneEntry> WindowsZones { get; init; } = [];
}

public sealed class ZoneEntry
{
    public string Iana { get; init; } = "";

    public string WindowsId { get; init; } = "";

    public string? LegacyWindowsId { get; init; }
}

public sealed class LanguageDataset
{
    public int Version { get; init; }

    public List<LanguageRecord> Languages { get; init; } = [];
}

public sealed class LanguageRecord
{
    public string Tag { get; init; } = "";

    public LocalizedName Name { get; init; } = new();
}
