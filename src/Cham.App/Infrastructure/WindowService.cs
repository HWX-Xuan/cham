using System.Windows;
using Cham.App.Views;

namespace Cham.App.Infrastructure;

/// <summary>Creates short-lived windows on demand. A closed WPF window can never be shown again.</summary>
public static class WindowService
{
    public static void ShowSettings(Window? owner)
    {
        var settings = new SettingsWindow();
        if (owner is { IsVisible: true })
        {
            settings.Owner = owner;
            settings.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else
        {
            settings.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        settings.Show();
        settings.Activate();
    }
}
