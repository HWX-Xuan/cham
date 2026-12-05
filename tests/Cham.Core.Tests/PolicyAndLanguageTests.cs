using Cham.Core.Models;
using Cham.Core.SystemIntegration;

namespace Cham.Core.Tests;

public class AutoSwitchPolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);

    private static AppSettings Settings(bool enabled = true, DateTimeOffset? lastSwitch = null) => new()
    {
        AutoSwitchEnabled = enabled,
        LastAutoSwitchUtc = lastSwitch,
    };

    [Fact]
    public void Switches_when_the_country_changes()
    {
        var policy = new AutoSwitchPolicy();
        Assert.True(policy.ShouldSwitch("JP", "CN", Settings(), Now, out var reason));
        Assert.Equal("ok", reason);
    }

    [Fact]
    public void Does_nothing_when_disabled()
    {
        var policy = new AutoSwitchPolicy();
        Assert.False(policy.ShouldSwitch("JP", "CN", Settings(enabled: false), Now, out var reason));
        Assert.Equal("auto-switch disabled", reason);
    }

    [Fact]
    public void Does_nothing_without_a_detected_country()
    {
        var policy = new AutoSwitchPolicy();
        Assert.False(policy.ShouldSwitch(null, "CN", Settings(), Now, out _));
        Assert.False(policy.ShouldSwitch("  ", "CN", Settings(), Now, out _));
    }

    [Fact]
    public void Does_nothing_when_already_there()
    {
        var policy = new AutoSwitchPolicy();
        Assert.False(policy.ShouldSwitch("jp", "JP", Settings(), Now, out var reason));
        Assert.Equal("already on detected country", reason);
    }

    [Fact]
    public void Respects_the_cooldown_window()
    {
        var policy = new AutoSwitchPolicy(TimeSpan.FromMinutes(10));
        var recent = Now.AddMinutes(-3);
        Assert.False(policy.ShouldSwitch("JP", "CN", Settings(lastSwitch: recent), Now, out var reason));
        Assert.Equal("cooldown", reason);
    }

    [Fact]
    public void Cooldown_expires()
    {
        var policy = new AutoSwitchPolicy(TimeSpan.FromMinutes(10));
        var old = Now.AddMinutes(-11);
        Assert.True(policy.ShouldSwitch("JP", "CN", Settings(lastSwitch: old), Now, out _));
    }

    [Fact]
    public void Default_cooldown_is_ten_minutes()
    {
        Assert.Equal(TimeSpan.FromMinutes(10), new AutoSwitchPolicy().Cooldown);
    }
}

public class LanguageServiceTests
{
    [Theory]
    [InlineData("ja", "JP", "ja-JP")]
    [InlineData("zh-Hans", "CN", "zh-Hans-CN")]
    [InlineData("pt-BR", "BR", "pt-BR")]
    [InlineData("en-US", "GB", "en-US")]
    public void Qualify_only_adds_a_region_when_missing(string tag, string country, string expected)
    {
        Assert.Equal(expected, LanguageService.Qualify(tag, country));
    }

    [Theory]
    [InlineData("ja", new[] { "en-US", "ja-JP" }, "ja-JP")]
    [InlineData("en", new[] { "en-GB", "en-US" }, "en-GB")]
    [InlineData("zh-Hans", new[] { "zh-Hans-CN", "en-US" }, "zh-Hans-CN")]
    [InlineData("ja", new[] { "en-US" }, null)]
    [InlineData("not a tag!", new[] { "en-US" }, null)]
    public void Resolve_installed_picks_the_best_available_tag(string requested, string[] installed, string? expected)
    {
        Assert.Equal(expected, LanguageService.ResolveInstalledTag(requested, installed));
    }

    [Fact]
    public void Resolve_prefers_an_exact_match()
    {
        Assert.Equal("en-US", LanguageService.ResolveInstalledTag("en-US", ["en-US", "en-GB"]));
    }
}
