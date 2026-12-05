using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using Cham.App.Infrastructure;
using Cham.App.ViewModels;
using Cham.App.Views;
using H.NotifyIcon;
using Application = System.Windows.Application;
using Color = System.Drawing.Color;

namespace Cham.App;

/// <summary>Owns the notification-area icons, their menu, the flyout and the toasts.</summary>
public sealed class TrayController : IDisposable
{
    private const int MaxIcons = 5;

    private readonly MainViewModel _viewModel;
    private readonly MainWindow _window;
    private readonly AppHost _host;
    private readonly List<TaskbarIcon> _icons = [];
    private readonly System.Windows.Threading.DispatcherTimer _retry;
    private int _attempts;
    private FlyoutWindow? _flyout;
    private bool _rebuilding;
    private string _signature = "";

    /// <summary>True once the shell accepted at least one of our icons.</summary>
    public bool IsCreated { get; private set; }

    public TrayController(MainViewModel viewModel, MainWindow window)
    {
        _viewModel = viewModel;
        _window = window;
        _host = AppHost.Current;

        BuildIcons();
        _signature = Signature();

        _retry = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(3),
        };
        _retry.Tick += (_, _) =>
        {
            if (IsCreated)
            {
                _retry.Stop();
                return;
            }

            _attempts++;
            foreach (var icon in _icons)
            {
                EnsureVisible(icon);
            }

            if (_attempts >= 10)
            {
                _retry.Stop();
            }
        };
        _retry.Start();
        EnsureAllVisible();

        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        _host.SettingsSaved += OnSettingsSaved;
        Loc.LanguageChanged += (_, _) => RefreshMenus();
    }

    /// <summary>One icon in brand mode, one per favourite (up to five) in favourites mode.</summary>
    private void BuildIcons()
    {
        foreach (var icon in _icons)
        {
            icon.Dispose();
        }

        _icons.Clear();

        var favorites = _host.Settings.Favorites;
        var useFavorites = string.Equals(_host.Settings.TrayIconMode, "favorites", StringComparison.OrdinalIgnoreCase)
                           && favorites.Count > 0;
        if (!useFavorites)
        {
            _icons.Add(CreateIcon(LoadBrandIcon(), "Cham", null));
            IsCreated = false;
            return;
        }

        var count = Math.Clamp(_host.Settings.TrayFavoriteCount, 1, MaxIcons);
        foreach (var code in favorites.Take(count))
        {
            var row = _viewModel.Countries.FirstOrDefault(c => string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase));
            var name = row?.DisplayName ?? code;
            var icon = LoadFlagIcon(code) ?? LoadBrandIcon();
            _icons.Add(CreateIcon(icon, $"Cham — {name}", code));
        }

        IsCreated = false;
    }

    private TaskbarIcon CreateIcon(Icon icon, string toolTip, string? countryCode)
    {
        var taskbar = new TaskbarIcon
        {
            ToolTipText = toolTip,
            NoLeftClickDelay = true,
            Icon = icon,
        };
        taskbar.TrayLeftMouseUp += (_, _) =>
        {
            if (countryCode is not null)
            {
                var row = _viewModel.Countries.FirstOrDefault(c => string.Equals(c.Code, countryCode, StringComparison.OrdinalIgnoreCase));
                if (row is not null)
                {
                    _viewModel.SelectCountry(row);
                }
            }

            ShowFlyout();
        };
        taskbar.TrayMouseDoubleClick += (_, _) => ShowMainWindow();
        taskbar.ContextMenu = BuildMenu();
        return taskbar;
    }

    private void EnsureAllVisible()
    {
        foreach (var icon in _icons)
        {
            EnsureVisible(icon);
        }
    }

    /// <summary>Creates a shell icon, retrying while explorer is restarting.</summary>
    private void EnsureVisible(TaskbarIcon icon)
    {
        try
        {
            icon.Visibility = Visibility.Visible;
            icon.ForceCreate(false);
            IsCreated = true;
            DiagnosticsLog.Write("TRAY: icon created");
        }
        catch (Exception ex)
        {
            DiagnosticsLog.Write($"TRAY: create failed ({_attempts}): {ex.GetType().Name}: {ex.Message}");
        }
    }

    private string Signature() => string.Join(
        "|",
        _host.Settings.TrayIconMode,
        _host.Settings.TrayFavoriteCount,
        string.Join(",", _host.Settings.Favorites));

    private void OnSettingsSaved(object? sender, EventArgs e)
    {
        // Favourite order, the icon mode and the icon count all live in settings.
        if (_rebuilding)
        {
            return;
        }

        var signature = Signature();
        if (signature == _signature)
        {
            return;
        }

        _rebuilding = true;
        try
        {
            _signature = signature;
            BuildIcons();
            EnsureAllVisible();
        }
        finally
        {
            _rebuilding = false;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainViewModel.Selected) or nameof(MainViewModel.HasSelection))
        {
            UpdateToolTips();
        }
    }

    private void UpdateToolTips()
    {
        if (!string.Equals(_host.Settings.TrayIconMode, "favorites", StringComparison.OrdinalIgnoreCase))
        {
            var country = _viewModel.Selected?.DisplayName;
            if (_icons.Count > 0)
            {
                _icons[0].ToolTipText = string.IsNullOrEmpty(country) ? "Cham" : $"Cham — {country}";
            }
        }
    }

    private void RefreshMenus()
    {
        foreach (var icon in _icons)
        {
            icon.ContextMenu = BuildMenu();
        }
    }

    /// <summary>Windows only accepts a real .ico HICON here; PNG input throws inside shell interop.</summary>
    private static Icon LoadBrandIcon()
    {
        try
        {
            // The .ico is embedded as a WPF resource, so it survives single-file publish.
            var resource = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/cham.ico"));
            if (resource?.Stream is { } stream)
            {
                using (stream)
                {
                    return new Icon(stream, 16, 16);
                }
            }

            var path = Path.Combine(AppContext.BaseDirectory, "Assets", "cham.ico");
            return new Icon(path, 16, 16);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.WriteLine($"brand icon unavailable: {ex.Message}");
            return SystemIcons.Application;
        }
    }

    /// <summary>Renders a circle flag into a 32 px HICON for the notification area.</summary>
    private static Icon? LoadFlagIcon(string countryCode)
    {
        try
        {
            var path = Path.Combine(AppContext.BaseDirectory, "flags", "circle", countryCode + ".png");
            if (!File.Exists(path))
            {
                return null;
            }

            using var source = new Bitmap(path);
            using var square = new Bitmap(32, 32);
            using (var graphics = Graphics.FromImage(square))
            {
                graphics.Clear(Color.Transparent);
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(source, 0, 0, 32, 32);
            }

            var handle = square.GetHicon();
            try
            {
                using var temporary = Icon.FromHandle(handle);
                return (Icon)temporary.Clone();
            }
            finally
            {
                DestroyIcon(handle);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.WriteLine($"flag icon unavailable: {ex.Message}");
            return null;
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr handle);

    private ContextMenu BuildMenu()
    {
        var menu = new ContextMenu();

        menu.Items.Add(MenuItem(Loc.Get("flyout.open"), ShowMainWindow));
        menu.Items.Add(MenuItem(Loc.Get("action.detectIp"), () => _ = _viewModel.DetectNowAsync()));

        // Quick switches for the pinned countries, mirroring the Android launcher shortcuts.
        var favorites = _host.Settings.Favorites;
        if (favorites.Count > 0)
        {
            menu.Items.Add(new Separator());
            var count = Math.Clamp(_host.Settings.TrayFavoriteCount, 1, MaxIcons);
            foreach (var code in favorites.Take(count))
            {
                var row = _viewModel.Countries.FirstOrDefault(c => string.Equals(c.Code, code, StringComparison.OrdinalIgnoreCase));
                var name = row?.DisplayName ?? code;
                var target = code;
                menu.Items.Add(MenuItem(Loc.Format("action.switchTo", name), () => _ = _viewModel.SwitchToCodeAsync(target)));
            }
        }

        menu.Items.Add(new Separator());
        menu.Items.Add(MenuItem(Loc.Get("action.settings"), ShowSettings));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuItem(Loc.Get("tray.exit"), Exit));
        return menu;
    }

    private static MenuItem MenuItem(string header, Action action)
    {
        var item = new MenuItem { Header = header, Padding = new Thickness(10, 5, 14, 5) };
        item.Click += (_, _) => action();
        return item;
    }

    public void ShowMainWindow()
    {
        _window.Show();
        _window.WindowState = WindowState.Normal;
        _window.Activate();
        _window.Topmost = true;
        _window.Topmost = false;
    }

    public void ShowFlyout()
    {
        _flyout ??= new FlyoutWindow(_viewModel);
        if (_flyout.IsVisible)
        {
            _flyout.Hide();
            return;
        }

        var area = SystemParameters.WorkArea;
        _flyout.Show();
        _flyout.UpdateLayout();
        _flyout.Left = area.Right - _flyout.ActualWidth + 12;
        _flyout.Top = area.Bottom - _flyout.ActualHeight + 12;
        _flyout.Activate();
    }

    public void ShowSettings() => WindowService.ShowSettings(_window);

    private void Exit()
    {
        _window.AllowClose = true;
        Dispose();
        Application.Current.Shutdown();
    }

    public void Dispose()
    {
        _retry.Stop();
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _host.SettingsSaved -= OnSettingsSaved;
        foreach (var icon in _icons)
        {
            icon.Dispose();
        }

        _icons.Clear();
    }
}
