using System.Diagnostics;
using System.Windows;
using System.Windows.Navigation;
using Cham.App.Infrastructure;
using Cham.App.ViewModels;

namespace Cham.App.Views;

public partial class SettingsWindow
{
    public SettingsWindow()
    {
        InitializeComponent();
        DataContext = new SettingsViewModel(AppHost.Current);
        Owner = Application.Current.MainWindow;
    }

    private void OnOpenRepository(object sender, RequestNavigateEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Debug.WriteLine("open repository failed: " + ex.Message);
        }

        e.Handled = true;
    }
}
