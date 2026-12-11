using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using XuanfuTodo.Controls;
using XuanfuTodo.Core;
using XuanfuTodo.ViewModels;
using XuanfuTodo.Views;
using Xunit;

namespace XuanfuTodo.Tests;

public class KindsPreviewTests
{
    [AvaloniaFact]
    public void Preview_shows_neon_band_and_a_red_alert_frame()
    {
        NeonClock.Frozen = 0.2;
        NeonClock.FrozenBlink = true;
        var dir = Path.Combine(Path.GetTempPath(), "xuanfu-kinds-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var now = new DateTimeOffset(2026, 12, 10, 15, 0, 0, TimeSpan.FromHours(8));
            var todos = new TodoStore(Path.Combine(dir, "todos.json"), poll: TimeSpan.FromHours(1));
            var settings = new SettingsStore(Path.Combine(dir, "settings.json"), poll: TimeSpan.FromHours(1));
            todos.TryUpdate(doc =>
            {
                doc.Items.Add(new TodoItem
                {
                    Id = "open",
                    Content = "给 Alex 准备安装包",
                    Kind = "window",
                    Completed = false,
                    CreatedAt = now,
                    WindowStart = "2026-12-10 14:00",
                    WindowEnd = "2026-12-10 16:00"
                });
                doc.Items.Add(new TodoItem
                {
                    Id = "late",
                    Content = "交电费",
                    Kind = "window",
                    Completed = false,
                    CreatedAt = now.AddDays(-2),
                    WindowStart = "2026-12-09 09:00",
                    WindowEnd = "2026-12-09 10:00"
                });
            });
            var vm = new MainViewModel(todos, settings) { Now = now };
            vm.Refresh();
            var panel = new TodoPanel
            {
                DataContext = vm,
                Width = 420,
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
            };
            var window = new Window
            {
                Width = 520,
                Height = 420,
                SystemDecorations = SystemDecorations.None,
                Background = new SolidColorBrush(Color.Parse("#8A8A8A")),
                Content = panel
            };
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var frame = window.CaptureRenderedFrame();
            Assert.NotNull(frame);
            var dest = Path.Combine(FindRepoRoot(), "docs", "kinds-v0.1.5.png");
            frame!.Save(dest);
            File.WriteAllText(
                Path.Combine(FindRepoRoot(), "docs", "kinds-v0.1.5.txt"),
                "Linux headless render, not a Windows screenshot." + Environment.NewLine
                + "Top item is an expired dated window with red alert blink on." + Environment.NewLine
                + "Bottom item is an active dated same-day window with neon band." + Environment.NewLine
                + "Blink period is 1 second, on for 0.5 second." + Environment.NewLine);
            todos.Dispose();
            settings.Dispose();
        }
        finally
        {
            NeonClock.Frozen = null;
            NeonClock.FrozenBlink = null;
            if (Directory.Exists(dir))
                Directory.Delete(dir, true);
        }
    }

    static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Directory.Build.props"))
                && Directory.Exists(Path.Combine(dir.FullName, "src")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("找不到仓库根目录。");
    }
}
