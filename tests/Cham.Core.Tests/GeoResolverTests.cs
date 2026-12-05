using Cham.Core.Geo;

namespace Cham.Core.Tests;

public class GeoResolverTests
{
    private sealed class FakeProvider(string id, string? country, string? city = null) : IGeoProvider
    {
        public string Id => id;

        public Task<GeoResult?> QueryAsync(string? ip, CancellationToken cancellationToken) =>
            Task.FromResult(country is null
                ? null
                : new GeoResult(id, ip ?? "203.0.113.7", country, null, city, null));
    }

    [Fact]
    public async Task Unanimous_answer_picks_the_country()
    {
        using var resolver = new GeoResolver([new FakeProvider("a", "JP"), new FakeProvider("b", "JP")]);
        var result = await resolver.ResolveAsync(null);
        Assert.Equal(ConsensusStatus.Unanimous, result.Status);
        Assert.Equal(["JP"], result.CandidateCountries);
    }

    [Fact]
    public async Task Disagreement_is_reported_as_a_conflict_with_candidates_ordered_by_votes()
    {
        using var resolver = new GeoResolver(
            [new FakeProvider("a", "JP"), new FakeProvider("b", "JP"), new FakeProvider("c", "KR")]);
        var result = await resolver.ResolveAsync(null);
        Assert.Equal(ConsensusStatus.Conflict, result.Status);
        Assert.Equal(["JP", "KR"], result.CandidateCountries);
        Assert.Equal("JP", result.WinnerProvider is null ? null : result.CandidateCountries[0]);
    }

    [Fact]
    public async Task No_answers_fails()
    {
        using var resolver = new GeoResolver([new FakeProvider("a", null), new FakeProvider("b", null)]);
        var result = await resolver.ResolveAsync(null);
        Assert.Equal(ConsensusStatus.Failed, result.Status);
        Assert.Empty(result.Results);
    }

    [Fact]
    public async Task Countryless_answers_are_failed_but_kept_for_diagnostics()
    {
        using var resolver = new GeoResolver([new FakeProvider("a", ""), new FakeProvider("b", null)]);
        var result = await resolver.ResolveAsync(null);
        Assert.Equal(ConsensusStatus.Failed, result.Status);
        Assert.Empty(result.CandidateCountries);
    }

    [Fact]
    public async Task A_hung_provider_does_not_block_the_consensus()
    {
        using var resolver = new GeoResolver([new SlowProvider(), new FakeProvider("b", "JP")]);
        var result = await resolver.ResolveAsync(null);
        Assert.Equal(ConsensusStatus.Unanimous, result.Status);
        Assert.Equal("JP", result.CandidateCountries[0]);
    }

    [Fact]
    public void Place_joins_the_available_parts()
    {
        var result = new GeoResult("p", "1.2.3.4", "JP", "Tokyo", "Chiyoda", "Asia/Tokyo");
        Assert.Equal("Chiyoda, Tokyo, JP", result.Place);
    }

    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7")]
    [InlineData(" 2001:db8::1 ", "2001:db8::1")]
    [InlineData("1.2.3.4/24", null)]
    [InlineData("example.com", null)]
    [InlineData("", null)]
    public void Manual_ips_are_validated(string input, string? expected)
    {
        var ok = Geo.IpText.TryNormalize(input, out var normalized);
        Assert.Equal(expected is not null, ok);
        Assert.Equal(expected, normalized);
    }

    private sealed class SlowProvider : IGeoProvider
    {
        public string Id => "slow";

        public async Task<GeoResult?> QueryAsync(string? ip, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return null;
        }
    }
}
