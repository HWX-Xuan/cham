using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Wpf.Ui.Controls;
using System.Windows.Controls;

namespace Cham.App.Views;

public partial class ToastWindow
{
    private static ToastWindow? _current;

    private readonly DispatcherTimer _dismissTimer;

    public ToastWindow(bool success)
    {
        InitializeComponent();
        _dismissTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4.2) };
        _dismissTimer.Tick += (_, _) => BeginFadeOut();

        if (!success)
        {
            Glyph.Symbol = SymbolRegular.Dismiss24;
            Glyph.Foreground = (System.Windows.Media.Brush)FindResource("Cham.Danger");
            IconBackground.SetResourceReference(Border.BackgroundProperty, "Cham.DangerSoft");
        }
    }

    public static void Show(string title, string message, bool success)
    {
        try
        {
            _current?.Close();
            var toast = new ToastWindow(success);
            _current = toast;
            toast.TitleText.Text = title;
            toast.MessageText.Text = message;
            toast.Show();
            toast.UpdateLayout();
            toast.PlaceBottomRight();
            toast.BeginFadeIn();
            toast._dismissTimer.Start();
        }
        catch (Exception)
        {
            // a toast must never break the app
        }
    }

    private void PlaceBottomRight()
    {
        var area = SystemParameters.WorkArea;
        Left = area.Right - Width - 8;
        Top = area.Bottom - ActualHeight - 8;
    }

    private void BeginFadeIn()
    {
        var animation = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
        };
        BeginAnimation(OpacityProperty, animation);
    }

    private void BeginFadeOut()
    {
        _dismissTimer.Stop();
        var animation = new DoubleAnimation(Opacity, 0, TimeSpan.FromMilliseconds(220))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn },
        };
        animation.Completed += (_, _) =>
        {
            if (ReferenceEquals(_current, this))
            {
                _current = null;
            }

            Close();
        };
        BeginAnimation(OpacityProperty, animation);
    }

    protected override void OnClosed(EventArgs e)
    {
        _dismissTimer.Stop();
        base.OnClosed(e);
    }
}
