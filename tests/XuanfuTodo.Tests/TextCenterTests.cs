using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using XuanfuTodo.Controls;
using XuanfuTodo.Core;
using XuanfuTodo.ViewModels;
using XuanfuTodo.Views;
using Xunit;

namespace XuanfuTodo.Tests;

public class TextCenterTests
{
    [AvaloniaFact]
    public void Text_block_centers_on_the_completion_circle()
    {
        NeonClock.Frozen = 0.15;
        var dir = Path.Combine(Path.GetTempPath(), "xuanfu-center-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var now = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
            var todos = new TodoStore(Path.Combine(dir, "todos.json"), poll: TimeSpan.FromHours(1));
            var settings = new SettingsStore(Path.Combine(dir, "settings.json"), poll: TimeSpan.FromHours(1));
            todos.TryUpdate(doc =>
            {
                doc.Items.Add(new TodoItem
                {
                    Id = "one-line",
                    Content = "大的",
                    Completed = false,
                    CreatedAt = now
                });
                doc.Items.Add(new TodoItem
                {
                    Id = "two-line",
                    Content = "交电费",
                    Completed = false,
                    CreatedAt = now,
                    DueAt = now.AddDays(-1)
                });
            });

            var vm = new MainViewModel(todos, settings) { Now = now };
            vm.Refresh();
            var panel = new TodoPanel
            {
                DataContext = vm,
                Width = 420,
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Stretch
            };
            var window = new Window
            {
                Width = 480,
                Height = 420,
                SystemDecorations = SystemDecorations.None,
                Background = new SolidColorBrush(Color.Parse("#8A8A8A")),
                Content = panel
            };
            window.Show();
            Dispatcher.UIThread.RunJobs();

            var cards = panel.GetVisualDescendants().OfType<TodoCard>().ToList();
            Assert.Equal(2, cards.Count);
            var single = cards.Single(card => card.TextContent.Children.OfType<TextBlock>().Count(block => block.IsVisible) == 1);
            var paired = cards.Single(card => card.TextContent.Children.OfType<TextBlock>().Count(block => block.IsVisible) >= 2);
            Assert.True(paired.TextContent.Bounds.Height > single.TextContent.Bounds.Height + 8);

            var deltas = new List<double>();
            foreach (var card in new[] { single, paired })
            {
                var circle = card.GetVisualDescendants().OfType<Button>().First(button => button.MinHeight >= 44);
                var textCenter = Center(card.TextContent, window);
                var circleCenter = Center(circle, window);
                var delta = textCenter.Y - circleCenter.Y;
                deltas.Add(delta);
                Assert.True(Math.Abs(delta) <= 1.0, $"文字块中心比圆圈中心偏了 {delta:0.00} 像素");
            }

            var frame = window.CaptureRenderedFrame();
            Assert.NotNull(frame);
            var dest = Path.Combine(FindRepoRoot(), "docs", "text-center-v0.1.3.png");
            frame!.Save(dest);
            File.WriteAllText(
                Path.Combine(FindRepoRoot(), "docs", "text-center-v0.1.3.txt"),
                "single-line delta px: " + deltas[0].ToString("0.00") + Environment.NewLine
                + "two-line block delta px: " + deltas[1].ToString("0.00") + Environment.NewLine
                + "Rendered on Linux (Avalonia headless), not a Windows screenshot." + Environment.NewLine);

            todos.Dispose();
            settings.Dispose();
        }
        finally
        {
            NeonClock.Frozen = null;
            if (Directory.Exists(dir))
                Directory.Delete(dir, true);
        }
    }

    static Point Center(Control control, Visual relativeTo)
    {
        var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), relativeTo);
        Assert.NotNull(point);
        return point!.Value;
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
