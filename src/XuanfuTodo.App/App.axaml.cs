using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using XuanfuTodo.Views;

namespace XuanfuTodo;

public class App : Application
{
    public static bool EnableMainWindow { get; set; } = true;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (EnableMainWindow && ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var window = new MainWindow();
            desktop.MainWindow = window;
            SetupTray(desktop, window);
        }

        base.OnFrameworkInitializationCompleted();
    }

    static void SetupTray(IClassicDesktopStyleApplicationLifetime desktop, MainWindow window)
    {
        var show = new NativeMenuItem("显示 / 隐藏");
        show.Click += (_, _) => window.ToggleVisible();
        var settings = new NativeMenuItem("设置");
        settings.Click += (_, _) => window.OpenSettings();
        var update = new NativeMenuItem("检查更新");
        update.Click += (_, _) => window.CheckForUpdatesManual();
        var exit = new NativeMenuItem("退出");
        exit.Click += (_, _) => window.ExitApp();

        var menu = new NativeMenu();
        menu.Items.Add(show);
        menu.Items.Add(settings);
        menu.Items.Add(update);
        menu.Items.Add(new NativeMenuItemSeparator());
        menu.Items.Add(exit);

        var icon = LoadIcon();
        if (icon != null)
            window.Icon = icon;

        var tray = new TrayIcon
        {
            Icon = icon,
            ToolTipText = "悬浮待办",
            IsVisible = true,
            Menu = menu
        };
        tray.Clicked += (_, _) => window.ToggleVisible();
        TrayIcon.SetIcons(Application.Current!, new TrayIcons { tray });

        desktop.ShutdownRequested += (_, _) => window.PrepareForExit();
    }

    static WindowIcon? LoadIcon()
    {
        try
        {
            using var stream = AssetLoader.Open(new Uri("avares://XuanfuTodo/Assets/app.ico"));
            var copy = new MemoryStream();
            stream.CopyTo(copy);
            copy.Position = 0;
            return new WindowIcon(copy);
        }
        catch
        {
            return null;
        }
    }
}
