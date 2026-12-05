namespace Cham.Core.Helper;

/// <summary>Wire format between the app and the elevated helper process.</summary>
public sealed record HelperRequest(string Op, string? WindowsId = null, string? LegacyId = null, bool? Enabled = null)
{
    public const string SetTimeZone = "set-timezone";
    public const string SetAutoTimeZone = "set-autotimezone";
    public const string Ping = "ping";
    public const string Shutdown = "shutdown";

    public static HelperRequest TimeZone(string windowsId, string? legacyId) => new(SetTimeZone, windowsId, legacyId);

    public static HelperRequest AutoTimeZone(bool enabled) => new(SetAutoTimeZone, Enabled: enabled);

    public static HelperRequest PingRequest { get; } = new(Ping);
}

public sealed record HelperResponse(bool Ok, string? Message = null);

public static class HelperChannel
{
    /// <summary>Named pipe the helper listens on. Must match <c>Cham.Helper</c>.</summary>
    public const string PipeName = "cham.helper.v1";

    public const string ExecutableName = "Cham.Helper.exe";
}
