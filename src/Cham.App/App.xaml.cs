using System.Windows;
using System.Windows.Threading;
using Cham.App.Infrastructure;
using Cham.App.ViewModels;
using Cham.App.Views;
using System.IO;

namespace Cham.App;

public partial class App : Application
{
    private Mutex? _singleInstance;
    private TrayController? _tray;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstance = new Mutex(true, @"Local\Cham.SingleInstance", out var isFirst);
        if (!isFirst)
        {
            MessageBox.Show(
                "Cham 已经在运行，请查看任务栏通知区域。\nCham is already running — look for it in the notification area.",
                "Cham",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown();
            return;
        }

        DispatcherUnhandledException += OnUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) => Log("FATAL: " + args.ExceptionObject);
        TaskScheduler.UnobservedTaskException += (_, args) => Log("TASK: " + args.Exception);
        SessionEnding += (_, args) => Log("SESSION-ENDING: " + args.ReasonSessionEnding);

        try
        {
            var host = AppHost.Initialize();
            ThemeService.Apply(host.Settings.Theme);
            Loc.Apply(host.Settings.UiLanguage);

            var viewModel = new MainViewModel(host);
            var window = new MainWindow(viewModel);

            // Wire these here, not in the tray controller: the shell can be unavailable
            // while settings and toasts must keep working.
            viewModel.ToastRequested = (title, message, success) => ToastWindow.Show(title, message, success);
            viewModel.SettingsRequested = () => WindowService.ShowSettings(window);

            var renderPath = ParseRenderPath(e.Args);

            MainWindow = window;
            window.Show();
            Log("STARTED: " + Environment.ProcessId);

            if (renderPath is null && Environment.GetEnvironmentVariable("CHAM_NO_TRAY") != "1")
            {
                // The tray is a convenience: a shell that refuses icons must never stop Cham.
                try
                {
                    _tray = new TrayController(viewModel, window);
                    if (!host.Settings.TrayHintShown)
                    {
                        host.Settings.TrayHintShown = true;
                        host.Save();
                        ToastWindow.Show(Loc.Get("tray.hintTitle"), Loc.Get("tray.hintMessage"), true);
                    }
                }
                catch (Exception trayError)
                {
                    Log("TRAY-INIT: " + trayError);
                }
            }

            if (renderPath is not null)
            {
                RenderAndExit(window, viewModel, renderPath, e.Args);
                return;
            }

            _ = viewModel.InitializeAsync();
        }
        catch (Exception ex)
        {
            Log("STARTUP: " + ex);
            MessageBox.Show(
                "Cham 启动失败 / Cham failed to start:\n\n" + ex.Message,
                "Cham",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private static string? ParseRenderPath(string[] args)
    {
        foreach (var arg in args)
        {
            if (arg.StartsWith("--render=", StringComparison.OrdinalIgnoreCase))
            {
                return arg["--render=".Length..].Trim('"');
            }
        }

        return null;
    }

    private void RenderAndExit(MainWindow window, MainViewModel viewModel, string path, string[] args)
    {
        try
        {
            var forced = args.FirstOrDefault(a => a.StartsWith("--theme=", StringComparison.OrdinalIgnoreCase))?["--theme=".Length..];
            if (forced is not null)
            {
                ThemeService.Apply(forced);
            }

            window.Left = -20000;
            window.Top = -20000;
            viewModel.Selected = viewModel.Countries.FirstOrDefault(c => c.Country.Code == "JP") ?? viewModel.Countries.FirstOrDefault();

            var view = args.FirstOrDefault(a => a.StartsWith("--view=", StringComparison.OrdinalIgnoreCase))?["--view=".Length..] ?? "main";
            Window target = view switch
            {
                "settings" => new SettingsWindow(),
                "flyout" => new FlyoutWindow(viewModel),
                "toast" => CreateToast(),
                _ => window,
            };

            if (!ReferenceEquals(target, window))
            {
                target.Left = -20000;
                target.Top = -20000;
                target.Show();
            }

            target.UpdateLayout();
            target.Dispatcher.Invoke(() => { }, DispatcherPriority.Loaded);
            target.UpdateLayout();
            Snapshotter.Save((FrameworkElement)target.Content, path);
            Log("RENDERED: " + path);
        }
        catch (Exception ex)
        {
            Log("RENDER: " + ex);
        }

        window.AllowClose = true;
        window.Close();
        Shutdown();
    }

    private static ToastWindow CreateToast()
    {
        var toast = new ToastWindow(true);
        toast.TitleText.Text = "Cham — 日本";
        toast.MessageText.Text = "已切换到 UTC+9 · 东京标准时间 / Tokyo Standard Time";
        return toast;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Log("EXIT: " + e.ApplicationExitCode);
        _tray?.Dispose();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log("DISPATCHER: " + e.Exception);
        e.Handled = true;
        MessageBox.Show(
            "发生未处理的错误 / Unexpected error:\n\n" + e.Exception.Message,
            "Cham",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }

    private static void Log(string message)
    {
        try
        {
            var directory = Path.Combine(Path.GetTempPath(), "Cham");
            Directory.CreateDirectory(directory);
            File.AppendAllText(
                Path.Combine(directory, "app.log"),
                $"{DateTimeOffset.Now:O} {message}{Environment.NewLine}");
        }
        catch (Exception)
        {
            // logging must never throw
        }
    }
}
