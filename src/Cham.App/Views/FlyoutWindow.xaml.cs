using System.Windows;
using Cham.App.ViewModels;

namespace Cham.App.Views;

public partial class FlyoutWindow
{
    private readonly MainViewModel _viewModel;

    public FlyoutWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
    }

    /// <summary>Suppresses hide-on-deactivate, e.g. while the settings window is open.</summary>
    public bool KeepOpen { get; set; }

    private void OnDeactivated(object? sender, EventArgs e)
    {
        if (!KeepOpen)
        {
            Hide();
        }
    }

    private void OnOpenMain(object sender, RoutedEventArgs e)
    {
        KeepOpen = true;
        try
        {
            Application.Current.MainWindow?.Show();
            Application.Current.MainWindow?.Activate();
        }
        finally
        {
            KeepOpen = false;
            Hide();
        }
    }
}
