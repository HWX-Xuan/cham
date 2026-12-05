using System.Text.Json;
using Cham.Core.Models;

namespace Cham.Core.Data;

/// <summary>Maps IANA zone ids to the Windows ids that <c>tzutil</c> accepts.</summary>
public sealed class TimeZoneCatalog
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly Dictionary<string, ZoneEntry> _byIana;
    private readonly Dictionary<string, string> _alias;
    private readonly Dictionary<string, ZoneEntry> _byWindows;
    private readonly Dictionary<string, ZoneEntry> _byLegacyWindows;

    private TimeZoneCatalog(ZoneDataset dataset)
    {
        _byIana = new Dictionary<string, ZoneEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var zone in dataset.Zones)
        {
            _byIana[zone.Iana] = zone;
        }

        _alias = new Dictionary<string, string>(dataset.Aliases, StringComparer.OrdinalIgnoreCase);
        _byWindows = new Dictionary<string, ZoneEntry>(StringComparer.OrdinalIgnoreCase);
        _byLegacyWindows = new Dictionary<string, ZoneEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var zone in dataset.WindowsZones)
        {
            _byWindows[zone.WindowsId] = zone;
            if (!string.IsNullOrEmpty(zone.LegacyWindowsId))
            {
                _byLegacyWindows[zone.LegacyWindowsId] = zone;
            }
        }

        WindowsIds = [.. dataset.WindowsZones.Select(z => z.WindowsId).Order(StringComparer.Ordinal)];
    }

    public IReadOnlyList<string> WindowsIds { get; }

    public static TimeZoneCatalog Load(string dataDirectory)
    {
        var path = Path.Combine(dataDirectory, "windows-zones.json");
        using var stream = File.OpenRead(path);
        var dataset = JsonSerializer.Deserialize<ZoneDataset>(stream, JsonOptions)
            ?? throw new InvalidDataException($"Unable to parse {path}");
        return new TimeZoneCatalog(dataset);
    }

    public string Canonicalize(string iana) =>
        _alias.TryGetValue(iana, out var canonical) ? canonical : iana;

    public ZoneEntry? FindByIana(string iana)
    {
        var canonical = Canonicalize(iana);
        return _byIana.TryGetValue(canonical, out var zone) ? zone : null;
    }

    public ZoneEntry? FindByWindowsId(string? windowsId)
    {
        if (string.IsNullOrWhiteSpace(windowsId))
        {
            return null;
        }

        return _byWindows.TryGetValue(windowsId, out var zone) ? zone
            : _byLegacyWindows.TryGetValue(windowsId, out var legacy) ? legacy
            : null;
    }

    /// <summary>Best-effort canonical IANA id for a Windows zone id (may be null for unknown ids).</summary>
    public string? IanaForWindows(string? windowsId) => FindByWindowsId(windowsId)?.Iana;

    /// <summary>Current UTC offset of a Windows zone id, for display purposes.</summary>
    public static TimeSpan? OffsetOf(string windowsId)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(windowsId).GetUtcOffset(DateTimeOffset.UtcNow);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return null;
        }
    }
}
