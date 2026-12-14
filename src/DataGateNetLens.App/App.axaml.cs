using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using DataGateNetLens.App.Localization;
using DataGateNetLens.App.Controls;
using DataGateNetLens.App.Services;
using DataGateNetLens.App.ViewModels;

namespace DataGateNetLens.App;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            Start(desktop);

        base.OnFrameworkInitializationCompleted();
    }

    private void Start(IClassicDesktopStyleApplicationLifetime desktop)
    {
        ThemeSetting.Apply(ThemeSetting.Load());
        Strings.Language = LanguageSetting.Load();
        CrashLog.AttachUi();
        var user = UserSettings.Load();
        var client = new ServiceClient();
        var icon = CreateIcon();
        var exiting = false;
        var paused = false;
        MainViewModel viewModel = null!;
        MainWindow window = null!;

        // Closing the window only hides it, so notifications keep arriving from the tray.
        desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        void Open()
        {
            window.Show();
            window.WindowState = WindowState.Normal;
            window.Activate();
        }

        Program.Instance?.OnShowRequested(() => Dispatcher.UIThread.Post(Open));

        var tray = new TrayIcon { Icon = icon, ToolTipText = "DataGate NetLens" };
        tray.Clicked += (_, _) => Open();
        TrayIcon.SetIcons(this, [tray]);

        var notifier = new Notifier(() =>
        {
            Open();
            viewModel.Show(MainViewModel.LogPage);
        });

        // Texts are taken when the window is built, so another language means a new window.
        void Build()
        {
            var previous = viewModel;
            previous?.Detach();
            viewModel = new MainViewModel(client, user, previous);
            viewModel.ImportantEvents += events =>
            {
                var wanted = events.Where(e => !paused && user.Wants(e.Kind)).ToList();
                if (wanted.Count > 0)
                    notifier.Notify(wanted);
            };
            viewModel.LiveReceived += live => tray.ToolTipText =
                $"DataGate NetLens\n↓ {Format.Rate(live.Down)}  ↑ {Format.Rate(live.Up)}";
            viewModel.LanguageChanged += () => Dispatcher.UIThread.Post(() =>
            {
                var old = window;
                var visible = old.IsVisible;
                Build();
                if (visible)
                {
                    window.Position = old.Position;
                    window.Show();
                }

                exiting = true;
                old.Close();
                exiting = false;
            });

            window = new MainWindow { DataContext = viewModel, Icon = icon };
            var built = window;
            WindowMemory.Restore(built, user);
            built.Closing += (_, e) =>
            {
                WindowMemory.Remember(built, user);
                if (exiting)
                    return;

                e.Cancel = true;
                if (!user.CloseToTray)
                {
                    exiting = true;
                    Dispatcher.UIThread.Post(() => desktop.Shutdown());
                    return;
                }

                built.Hide();
                if (!user.TrayHintShown)
                {
                    user.TrayHintShown = true;
                    user.Save();
                    notifier.Tell(Strings.T("StillRunning"));
                }
            };

            var open = new NativeMenuItem(Strings.T("TrayOpen"));
            open.Click += (_, _) => Open();
            var pause = new NativeMenuItem(Strings.T("TrayPause"))
            {
                ToggleType = MenuItemToggleType.CheckBox,
                IsChecked = paused,
            };
            pause.Click += (_, _) => pause.IsChecked = paused = !paused;
            var settings = new NativeMenuItem(Strings.T("NavSettings"));
            settings.Click += (_, _) =>
            {
                Open();
                viewModel.Show(MainViewModel.SettingsPage);
            };
            var exit = new NativeMenuItem(Strings.T("TrayExit"));
            exit.Click += (_, _) =>
            {
                WindowMemory.Remember(window, user);
                exiting = true;
                desktop.Shutdown();
            };
            tray.Menu = [open, pause, settings, exit];
        }

        Build();
        // A window assigned as MainWindow is shown at startup, so the tray start leaves it unassigned.
        if (desktop.Args?.Contains(Program.TrayArgument) != true)
            desktop.MainWindow = window;

        var cancellation = new CancellationTokenSource();
        desktop.Exit += (_, _) => cancellation.Cancel();
        _ = client.RunAsync(cancellation.Token);
    }

    // Drawn in code: three bars, so there is no image file to maintain.
    private static WindowIcon CreateIcon()
    {
        using var bitmap = new RenderTargetBitmap(new PixelSize(32, 32));
        using (var context = bitmap.CreateDrawingContext())
        {
            context.DrawRectangle(new SolidColorBrush(Color.Parse("#2F6FE4")), null, new Rect(0, 0, 32, 32), 7, 7);
            context.FillRectangle(Brushes.White, new Rect(7, 17, 4, 9));
            context.FillRectangle(Palette.DownloadBrush, new Rect(14, 7, 4, 19));
            context.FillRectangle(Brushes.White, new Rect(21, 13, 4, 13));
        }

        using var stream = new MemoryStream();
        bitmap.Save(stream, new PngBitmapEncoderOptions());
        stream.Position = 0;
        return new WindowIcon(stream);
    }
}
