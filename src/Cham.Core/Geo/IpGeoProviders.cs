using System.Net;
using System.Text.Json;

namespace Cham.Core.Geo;

/// <summary>Shared plumbing for the keyless JSON geo providers.</summary>
internal abstract class JsonGeoProvider : IGeoProvider
{
    private readonly HttpClient _http;

    protected JsonGeoProvider(HttpClient http) => _http = http;

    public abstract string Id { get; }

    public async Task<GeoResult?> QueryAsync(string? ip, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            using var response = await _http
                .GetAsync(BuildUrl(ip), HttpCompletionOption.ResponseContentRead, timeout.Token)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var json = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(json);
            return Parse(doc.RootElement);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }

    protected abstract string BuildUrl(string? ip);

    protected abstract GeoResult? Parse(JsonElement root);

    protected static string? Str(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    protected static string? Nested(JsonElement root, string parent, string name) =>
        root.TryGetProperty(parent, out var child) && child.ValueKind == JsonValueKind.Object
            ? Str(child, name)
            : null;
}

/// <summary>ipapi.co — JSON, no key, HTTPS.</summary>
internal sealed class IpApiCoProvider(HttpClient http) : JsonGeoProvider(http)
{
    public override string Id => "ipapi.co";

    protected override string BuildUrl(string? ip) =>
        string.IsNullOrEmpty(ip) ? "https://ipapi.co/json/" : $"https://ipapi.co/{ip}/json/";

    protected override GeoResult? Parse(JsonElement root)
    {
        if (Str(root, "error") is not null)
        {
            return null;
        }

        return new GeoResult(Id, Str(root, "ip"), Str(root, "country_code"), Str(root, "region"), Str(root, "city"), Str(root, "timezone"));
    }
}

/// <summary>ipwho.is — JSON, no key, HTTPS.</summary>
internal sealed class IpWhoIsProvider(HttpClient http) : JsonGeoProvider(http)
{
    public override string Id => "ipwho.is";

    protected override string BuildUrl(string? ip) =>
        string.IsNullOrEmpty(ip) ? "https://ipwho.is/" : $"https://ipwho.is/{ip}";

    protected override GeoResult? Parse(JsonElement root)
    {
        if (root.TryGetProperty("success", out var ok) && ok.ValueKind == JsonValueKind.False)
        {
            return null;
        }

        var country = Str(root, "country_code");
        return country is null
            ? null
            : new GeoResult(Id, Str(root, "ip"), country, Str(root, "region"), Str(root, "city"), Nested(root, "timezone", "id"));
    }
}

/// <summary>ipinfo.io — JSON, no key, HTTPS.</summary>
internal sealed class IpInfoProvider(HttpClient http) : JsonGeoProvider(http)
{
    public override string Id => "ipinfo.io";

    protected override string BuildUrl(string? ip) =>
        string.IsNullOrEmpty(ip) ? "https://ipinfo.io/json" : $"https://ipinfo.io/{ip}/json";

    protected override GeoResult? Parse(JsonElement root)
    {
        var country = Str(root, "country");
        if (string.IsNullOrWhiteSpace(country) || country.Length != 2)
        {
            return null;
        }

        return new GeoResult(Id, Str(root, "ip"), country, Str(root, "region"), Str(root, "city"), Str(root, "timezone"));
    }
}

/// <summary>freeipapi.com — JSON, no key, HTTPS.</summary>
internal sealed class FreeIpApiProvider(HttpClient http) : JsonGeoProvider(http)
{
    public override string Id => "freeipapi.com";

    protected override string BuildUrl(string? ip) =>
        string.IsNullOrEmpty(ip) ? "https://freeipapi.com/api/json" : $"https://freeipapi.com/api/json/{ip}";

    protected override GeoResult? Parse(JsonElement root)
    {
        var country = Str(root, "countryCode");
        return string.IsNullOrWhiteSpace(country) || country.Length != 2
            ? null
            : new GeoResult(Id, Str(root, "ipAddress"), country, Str(root, "regionName"), Str(root, "cityName"), Str(root, "timeZone"));
    }
}

public static class IpText
{
    /// <summary>Accepts a bare IPv4/IPv6 literal (no CIDR, no hostnames).</summary>
    public static bool TryNormalize(string? text, out string? ip)
    {
        ip = null;
        var trimmed = text?.Trim();
        if (string.IsNullOrEmpty(trimmed) || trimmed.Length > 45)
        {
            return false;
        }

        // CIDR prefixes and "host:port" are not valid IP input.
        if (trimmed.Contains('/') || !IPAddress.TryParse(trimmed, out var parsed))
        {
            return false;
        }

        ip = parsed.ToString();
        return true;
    }
}
