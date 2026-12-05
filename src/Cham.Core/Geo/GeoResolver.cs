namespace Cham.Core.Geo;

/// <summary>
/// Queries several providers in parallel and decides what the user should be offered:
/// unanimous answer, conflicting candidates (VPN / split routes), or a total failure.
/// </summary>
public sealed class GeoResolver : IDisposable
{
    private readonly HttpClient _http;
    private readonly IReadOnlyList<IGeoProvider> _providers;

    public GeoResolver(IEnumerable<IGeoProvider> providers, HttpClient? http = null)
    {
        _providers = [.. providers];
        _http = http ?? CreateDefaultClient();
    }

    public static HttpClient CreateDefaultClient()
    {
        var handler = new HttpClientHandler { AutomaticDecompression = System.Net.DecompressionMethods.All };
        var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Cham/0.1 (+https://github.com/HWX_Xuan/Cham)");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        return client;
    }

    public static IReadOnlyList<IGeoProvider> CreateDefaultProviders(HttpClient http) =>
    [
        new IpWhoIsProvider(http),
        new IpApiCoProvider(http),
        new IpInfoProvider(http),
        new FreeIpApiProvider(http),
    ];

    public IReadOnlyList<IGeoProvider> Providers => _providers;

    /// <summary>Runs every provider concurrently; gives up after 8 s overall.</summary>
    public async Task<ConsensusResult> ResolveAsync(string? ip, CancellationToken cancellationToken = default)
    {
        using var overall = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        overall.CancelAfter(TimeSpan.FromSeconds(8));

        var tasks = _providers
            .Select(p => p.QueryAsync(ip, overall.Token))
            .ToList();

        GeoResult?[] answers;
        try
        {
            answers = await Task.WhenAll(tasks).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            answers = tasks.Select(t => t.IsCompletedSuccessfully ? t.Result : null).ToArray();
        }

        var results = answers.Where(a => a is not null).Select(a => a!).ToList();
        if (results.Count == 0)
        {
            return new ConsensusResult(ConsensusStatus.Failed, [], [], null);
        }

        var byCountry = results
            .Where(r => !string.IsNullOrWhiteSpace(r.CountryCode))
            .GroupBy(r => r.CountryCode!.ToUpperInvariant())
            .OrderByDescending(g => g.Count())
            .ToList();

        if (byCountry.Count == 0)
        {
            return new ConsensusResult(ConsensusStatus.Failed, results, [], null);
        }

        if (byCountry.Count == 1)
        {
            var winner = byCountry[0];
            return new ConsensusResult(
                ConsensusStatus.Unanimous,
                results,
                [winner.Key],
                winner.First().Provider);
        }

        return new ConsensusResult(
            ConsensusStatus.Conflict,
            results,
            byCountry.Select(g => g.Key).ToList(),
            byCountry[0].First().Provider);
    }

    public void Dispose() => _http.Dispose();
}
