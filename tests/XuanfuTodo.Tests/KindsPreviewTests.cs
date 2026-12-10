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
            var now = new DateTimeOffset(2026, 12, 10, 15, 0, 0, TimeSpan.Zero);
            var todos = new TodoStore(Path.Combine(dir, "todos.json"), poll: TimeSpan.FromHours(1));
            var settings = new SettingsStore(Path.Combine(dir, "settings.json"), poll: TimeSpan.FromHours(1));
            todos.TryUpdate(doc =>
            {
                doc.Items.Add(new TodoItem
                {
                    Id = "open",
                    Content = "给 Alex 准备安装包",
                    Kind = "dated",
                    Completed = false,
                    CreatedAt = now,
                    DueAt = now
                });
                doc.Items.Add(new TodoItem
                {
                    Id = "late",
                    Content = "交电费",
                    Kind = "dated",
                    Completed = false,
                    CreatedAt = now.AddDays(-2),
                    DueAt = now.AddDays(-1)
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
            var dest = Path.Combine(FindRepoRoot(), "docs", "kinds-v0.1.4.png");
            frame!.Save(dest);
            File.WriteAllText(
                Path.Combine(FindRepoRoot(), "docs", "kinds-v0.1.4.txt"),
                "Linux headless render, not a Windows screenshot." + Environment.NewLine
                + "The red border is the lit frame of a blink. The off frame has no glow and no border." + Environment.NewLine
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
