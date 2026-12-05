using Cham.Core.Helper;
using Cham.Core.Models;

namespace Cham.Core.SystemIntegration;

public sealed record WriteOutcome(bool Success, string? ErrorKey = null, string? Detail = null, bool RestartRequired = false)
{
    public static WriteOutcome Ok(bool restartRequired = false) => new(true, null, null, restartRequired);

    public static WriteOutcome Fail(string errorKey, string? detail = null) => new(false, errorKey, detail);
}

/// <summary>Applies the Windows time zone, routing through the elevated helper when needed.</summary>
public sealed class TimeZoneService(HelperClient helper)
{
    public async Task<WriteOutcome> ApplyAsync(TimeZoneOption zone, CancellationToken cancellationToken = default)
    {
        if (SystemStateProbe.IsElevated())
        {
            var direct = await TryTzUtilAsync(zone, cancellationToken).ConfigureAwait(false);
            if (direct.Success)
            {
                return direct;
            }
        }

        var connect = await helper.ConnectAsync(TimeSpan.FromSeconds(25), launchIfMissing: true, cancellationToken)
            .ConfigureAwait(false);
        if (!connect.Ok)
        {
            return connect.Connect switch
            {
                HelperConnectResult.ElevationCancelled => WriteOutcome.Fail("error.elevationCancelled"),
                HelperConnectResult.NotFound => WriteOutcome.Fail("error.helperMissing"),
                _ => WriteOutcome.Fail("error.helperUnavailable", connect.Message),
            };
        }

        var response = await helper.SendAsync(HelperRequest.TimeZone(zone.WindowsId, zone.LegacyWindowsId), cancellationToken)
            .ConfigureAwait(false);
        return response.Ok
            ? WriteOutcome.Ok()
            : WriteOutcome.Fail("error.timeZoneApplyFailed", response.Message);
    }

    public async Task<WriteOutcome> SetAutomaticAsync(bool enabled, CancellationToken cancellationToken = default)
    {
        if (SystemStateProbe.IsElevated())
        {
            var result = await RunScAsync(enabled ? "auto" : "demand", cancellationToken).ConfigureAwait(false);
            if (result.Success)
            {
                return WriteOutcome.Ok();
            }
        }

        var connect = await helper.ConnectAsync(TimeSpan.FromSeconds(25), true, cancellationToken).ConfigureAwait(false);
        if (!connect.Ok)
        {
            return connect.Connect == HelperConnectResult.ElevationCancelled
                ? WriteOutcome.Fail("error.elevationCancelled")
                : WriteOutcome.Fail("error.helperUnavailable", connect.Message);
        }

        var response = await helper.SendAsync(HelperRequest.AutoTimeZone(enabled), cancellationToken).ConfigureAwait(false);
        return response.Ok
            ? WriteOutcome.Ok()
            : WriteOutcome.Fail("error.timeZoneApplyFailed", response.Message);
    }

    private static async Task<WriteOutcome> TryTzUtilAsync(TimeZoneOption zone, CancellationToken cancellationToken)
    {
        var result = await ProcessRunner
            .RunAsync("tzutil.exe", ["/s", zone.WindowsId], TimeSpan.FromSeconds(15), cancellationToken)
            .ConfigureAwait(false);
        if (result.Ok)
        {
            return WriteOutcome.Ok();
        }

        if (!string.IsNullOrEmpty(zone.LegacyWindowsId))
        {
            var legacy = await ProcessRunner
                .RunAsync("tzutil.exe", ["/s", zone.LegacyWindowsId], TimeSpan.FromSeconds(15), cancellationToken)
                .ConfigureAwait(false);
            if (legacy.Ok)
            {
                return WriteOutcome.Ok();
            }
        }

        return WriteOutcome.Fail("error.timeZoneApplyFailed", result.StandardError);
    }

    private static async Task<WriteOutcome> RunScAsync(string startMode, CancellationToken cancellationToken)
    {
        var config = await ProcessRunner
            .RunAsync("sc.exe", ["config", "tzautoupdate", "start=", startMode], TimeSpan.FromSeconds(15), cancellationToken)
            .ConfigureAwait(false);
        return config.Ok
            ? WriteOutcome.Ok()
            : WriteOutcome.Fail("error.timeZoneApplyFailed", config.StandardError);
    }
}
