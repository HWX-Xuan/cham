namespace Cham.Core.Geo;

/// <summary>One provider's answer for an IP lookup.</summary>
public sealed record GeoResult(
    string Provider,
    string? Ip,
    string? CountryCode,
    string? Region,
    string? City,
    string? IanaTimeZone)
{
    /// <summary>Human readable place for the UI, e.g. <c>Tokyo, Japan</c>.</summary>
    public string Place =>
        string.Join(", ", new[] { City, Region, CountryCode }.Where(s => !string.IsNullOrWhiteSpace(s)));
}

public enum ConsensusStatus
{
    /// <summary>Every provider agreed on the same country.</summary>
    Unanimous,

    /// <summary>Providers disagreed; the caller should let the user choose.</summary>
    Conflict,

    /// <summary>No provider answered.</summary>
    Failed,
}

public sealed record ConsensusResult(
    ConsensusStatus Status,
    IReadOnlyList<GeoResult> Results,
    IReadOnlyList<string> CandidateCountries,
    string? WinnerProvider)
{
    public static ConsensusResult Empty { get; } =
        new(ConsensusStatus.Failed, [], [], null);
}

public interface IGeoProvider
{
    string Id { get; }

    /// <summary>Query the provider; <paramref name="ip"/> null means "my own address".</summary>
    Task<GeoResult?> QueryAsync(string? ip, CancellationToken cancellationToken);
}
