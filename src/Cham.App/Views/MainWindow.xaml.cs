using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Cham.App.Infrastructure;
using Cham.App.ViewModels;

namespace Cham.App.Views;

public partial class MainWindow
{
    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    /// <summary>Set by the tray controller so a real exit is not swallowed by hide-on-close.</summary>
    public bool AllowClose { get; set; }

    public MainViewModel ViewModel => (MainViewModel)DataContext;

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (AllowClose)
        {
            return;
        }

        if (ViewModel.MinimizeToTray)
        {
            e.Cancel = true;
            Hide();
        }
    }

    /// <summary>Right click selects the row first, so the context menu always acts on what was clicked.</summary>
    private void OnCountryRightClick(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not DependencyObject source)
        {
            return;
        }

        if (ItemsControl.ContainerFromElement(CountryList, source) is not ListBoxItem { DataContext: CountryItemViewModel row })
        {
            return;
        }

        ViewModel.SelectCountry(row);
        CountryList.SelectedItem = row;
        e.Handled = true;
    }

    private void OnCountryMenuOpened(object sender, RoutedEventArgs e)
    {
        var selected = ViewModel.Selected;
        if (selected is null)
        {
            e.Handled = true;
            return;
        }

        FavoriteMenuItem.Header = Loc.Get(selected.IsFavorite ? "action.removeFavorite" : "action.addFavorite");
        ApplyMenuItem.Header = Loc.Get("action.apply");
        ApplyMenuItem.IsEnabled = !ViewModel.IsBusy;

        MoveUpMenuItem.Header = Loc.Get("action.moveUp");
        MoveDownMenuItem.Header = Loc.Get("action.moveDown");
        var canReorder = ViewModel.FavoritesOnly && selected.IsFavorite;
        MoveUpMenuItem.Visibility = canReorder ? Visibility.Visible : Visibility.Collapsed;
        MoveDownMenuItem.Visibility = canReorder ? Visibility.Visible : Visibility.Collapsed;
        MoveUpMenuItem.IsEnabled = canReorder && selected.FavoriteRank > 0;
        MoveDownMenuItem.IsEnabled = canReorder && selected.FavoriteRank < ViewModel.FavoriteCount - 1;
    }

    private void OnMoveUpMenuClick(object sender, RoutedEventArgs e) => ViewModel.MoveFavorite(-1);

    private void OnMoveDownMenuClick(object sender, RoutedEventArgs e) => ViewModel.MoveFavorite(1);

    private void OnToggleFavoriteMenuClick(object sender, RoutedEventArgs e) => ViewModel.ToggleFavorite();

    private void OnApplyMenuClick(object sender, RoutedEventArgs e) => _ = ViewModel.ApplyAsync();
}
