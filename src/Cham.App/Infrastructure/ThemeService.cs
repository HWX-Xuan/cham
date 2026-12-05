using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using Wpf.Ui.Appearance;

namespace Cham.App.Infrastructure;

/// <summary>
/// Applies light/dark mode for both WPF-UI chrome and Cham's own palette, keeping
/// Windows 10 and Windows 11 visually identical (no Mica/Acrylic).
/// </summary>
public static class ThemeService
{
    private static readonly Dictionary<string, string[]> Palettes = new(StringComparer.Ordinal)
    {
        ["light"] =
        [
            "#F4F6F5", "#FFFFFF", "#14000000", "#0F000000", "#16181A", "#5F6B69", "#8A9491",
            "#0D0F9D74", "#1F0F9D74", "#0A000000", "#0F9D74", "#0C8A66", "#2419C097", "#FFFFFF",
            "#D14343", "#22D14343", "#B8FFFFFF",
        ],
        ["dark"] =
        [
            "#0E1211", "#171C1B", "#1FFFFFFF", "#14FFFFFF", "#F1F5F4", "#9BAAA6", "#6F7C79",
            "#12FFFFFF", "#2A19C097", "#12FFFFFF", "#2ED3A0", "#27BE90", "#2E19C097", "#05231B",
            "#FF6B6B", "#2EFF6B6B", "#B8000000",
        ],
    };

    private static readonly string[] BrushKeys =
    [
        "Cham.WindowBg", "Cham.Card", "Cham.CardStroke", "Cham.Divider", "Cham.TextPrimary",
        "Cham.TextSecondary", "Cham.TextTertiary", "Cham.Hover", "Cham.Selected", "Cham.ChipBg",
        "Cham.Accent", "Cham.AccentHover", "Cham.AccentSoft", "Cham.OnAccent",
        "Cham.Danger", "Cham.DangerSoft", "Cham.BusyScrim",
    ];

    public static bool IsDark { get; private set; }

    public static event EventHandler? Changed;

    public static void Apply(string theme)
    {
        var dark = theme switch
        {
            "dark" => true,
            "light" => false,
            _ => IsSystemDark(),
        };

        IsDark = dark;
        try
        {
            ApplicationThemeManager.Apply(dark ? ApplicationTheme.Dark : ApplicationTheme.Light);
        }
        catch (Exception)
        {
            // Theme chrome is cosmetic; the palette below still applies.
        }

        var palette = Palettes[dark ? "dark" : "light"];
        var resources = Application.Current.Resources;
        for (var i = 0; i < BrushKeys.Length; i++)
        {
            var color = (Color)ColorConverter.ConvertFromString(palette[i]);
            resources[BrushKeys[i]] = new SolidColorBrush(color);
        }

        resources["Cham.HeroBrush"] = new LinearGradientBrush(
            (Color)ColorConverter.ConvertFromString(dark ? "#16241F" : "#EAFBF3"),
            (Color)ColorConverter.ConvertFromString(dark ? "#171C2B" : "#F2F5FF"),
            new Point(0, 0),
            new Point(1, 1));

        Changed?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>Reads the personalization flag; Windows 10 1809 and 11 both expose it.</summary>
    public static bool IsSystemDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (key?.GetValue("AppsUseLightTheme") is int light)
            {
                return light == 0;
            }
        }
        catch (Exception)
        {
            // fall through to a light default
        }

        return false;
    }
}
