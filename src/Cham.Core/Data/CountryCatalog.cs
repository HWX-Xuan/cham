using System.Globalization;
using System.Text.Json;
using Cham.Core.Models;

namespace Cham.Core.Data;

/// <summary>Loads <c>data/countries.json</c> and provides lookup + fuzzy search.</summary>
public sealed class CountryCatalog
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly Dictionary<string, Country> _byCode;
    private readonly List<Country> _ordered;

    private CountryCatalog(CountryDataset dataset)
    {
        Countries = dataset.Countries;
        CldrVersion = dataset.CldrVersion;
        _byCode = dataset.Countries.ToDictionary(c => c.Code, StringComparer.OrdinalIgnoreCase);
        _ordered = [.. dataset.Countries.OrderBy(c => c.Pinyin.Full, StringComparer.Ordinal)];
    }

    public IReadOnlyList<Country> Countries { get; }

    /// <summary>All countries ordered by Chinese pinyin (matches the zh picker convention).</summary>
    public IReadOnlyList<Country> Ordered => _ordered;

    public string CldrVersion { get; }

    public static CountryCatalog Load(string dataDirectory)
    {
        var path = Path.Combine(dataDirectory, "countries.json");
        using var stream = File.OpenRead(path);
        var dataset = JsonSerializer.Deserialize<CountryDataset>(stream, JsonOptions)
            ?? throw new InvalidDataException($"Unable to parse {path}");
        if (dataset.Countries.Count == 0)
        {
            throw new InvalidDataException($"{path} contains no countries");
        }

        return new CountryCatalog(dataset);
    }

    public Country? Find(string? code) =>
        code is not null && _byCode.TryGetValue(code, out var country) ? country : null;

    public Country? FindByIana(string? ianaZoneId)
    {
        if (string.IsNullOrEmpty(ianaZoneId))
        {
            return null;
        }

        // A zone can be listed for several territories (Asia/Tokyo is shared with
        // an Australian research station in tzdata); prefer the country for which
        // the zone is the primary one.
        foreach (var country in _ordered)
        {
            if (country.TimeZones.Any(z =>
                    z.IsDefault && string.Equals(z.Id, ianaZoneId, StringComparison.OrdinalIgnoreCase)))
            {
                return country;
            }
        }

        foreach (var country in _ordered)
        {
            if (country.TimeZones.Any(z => string.Equals(z.Id, ianaZoneId, StringComparison.OrdinalIgnoreCase)))
            {
                return country;
            }
        }

        return null;
    }

    /// <summary>Countries containing a special region whose default zone equals <paramref name="windowsId"/>.</summary>
    public Country? FindByWindowsZone(string windowsId)
    {
        Country? fallback = null;
        foreach (var country in _ordered)
        {
            if (!string.Equals(country.DefaultWindowsTimeZone, windowsId, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            fallback ??= country;
            // Prefer the country Windows considers the primary owner of the zone.
            if (country.TimeZones.Any(z => z.IsDefault && string.Equals(z.WindowsId, windowsId, StringComparison.OrdinalIgnoreCase)))
            {
                return country;
            }
        }

        return fallback;
    }

    /// <summary>Ranked search across Chinese, English, native names, pinyin and ISO codes.</summary>
    public IReadOnlyList<Country> Search(string? term, CultureInfo? culture = null)
    {
        var query = (term ?? string.Empty).Trim();
        if (query.Length == 0)
        {
            return _ordered;
        }

        var results = new List<(Country Country, int Score)>();
        foreach (var country in _ordered)
        {
            var score = Score(country, query);
            if (score > 0)
            {
                results.Add((country, score));
            }
        }

        return results
            .OrderByDescending(r => r.Score)
            .ThenBy(r => r.Country.Pinyin.Full, StringComparer.Ordinal)
            .Select(r => r.Country)
            .ToList();
    }

    private static int Score(Country country, string query)
    {
        if (string.Equals(country.Code, query, StringComparison.OrdinalIgnoreCase)
            || string.Equals(country.Alpha3, query, StringComparison.OrdinalIgnoreCase))
        {
            return 100;
        }

        var candidates = new[]
        {
            country.Name.ZhHans,
            country.Name.En,
            country.Name.Native,
            country.Name.NativeLanguage,
            country.Pinyin.Full,
            country.Pinyin.Initials,
        };

        var best = 0;
        foreach (var candidate in candidates)
        {
            if (string.IsNullOrEmpty(candidate))
            {
                continue;
            }

            if (candidate.StartsWith(query, StringComparison.OrdinalIgnoreCase))
            {
                best = Math.Max(best, 80);
            }
            else if (candidate.StartsWith(query, StringComparison.Ordinal))
            {
                best = Math.Max(best, 78);
            }
            else if (candidate.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                best = Math.Max(best, 55);
            }
        }

        return best;
    }
}
