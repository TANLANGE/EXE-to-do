using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SkiaSharp;
using XuanfuTodo.Controls;
using XuanfuTodo.Core;
using XuanfuTodo.ViewModels;
using XuanfuTodo.Views;
using Xunit;

namespace XuanfuTodo.Tests;

public class PanelSnapshotTests
{
    [AvaloniaFact]
    public void Panel_renders_staggered_neon_borders_over_a_wallpaper()
    {
        NeonClock.Frozen = 0.08;
        var dir = Path.Combine(Path.GetTempPath(), "xuanfu-shot-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var now = LocalNoon(2026, 12, 10);
            var todos = new TodoStore(Path.Combine(dir, "todos.json"), poll: TimeSpan.FromHours(1));
            var settings = new SettingsStore(Path.Combine(dir, "settings.json"), poll: TimeSpan.FromHours(1));
            todos.Clock = () => LocalNoon(2026, 12, 1);
            todos.TryUpdate(doc =>
            {
                doc.Items.Add(Make("bill-001", "交电费", LocalNoon(2026, 12, 9), false));
                doc.Items.Add(Make("pack-002", "给 Alex 准备安装包", LocalNoon(2026, 12, 10), false));
                doc.Items.Add(Make("repo-003", "建好公开仓库", LocalNoon(2026, 12, 10), true));
                doc.Items.Add(Make("note-004", "写给 Agent 的数据说明", LocalNoon(2026, 12, 12), false));
            });

            var vm = new MainViewModel(todos, settings) { Now = now };
            vm.Refresh();
            var panel = new TodoPanel
            {
                DataContext = vm,
                Width = 380,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Stretch,
                Margin = new Thickness(0, 28, 40, 36)
            };
            using var wallpaper = Wallpaper();
            var window = new Window
            {
                Width = 1200,
                Height = 720,
                SystemDecorations = SystemDecorations.None,
                Background = new ImageBrush(wallpaper) { Stretch = Stretch.Fill },
                Content = panel,
                WindowStartupLocation = WindowStartupLocation.Manual
            };
            window.Show();
            Dispatcher.UIThread.RunJobs();

            var first = window.CaptureRenderedFrame();
            Assert.NotNull(first);
            NeonClock.Frozen = 0.62;
            InvalidateAll(panel);
            Dispatcher.UIThread.RunJobs();
            var second = window.CaptureRenderedFrame();
            Assert.NotNull(second);
            Assert.NotEqual(Fingerprint(first!), Fingerprint(second!));

            NeonClock.Frozen = 0.2;
            InvalidateAll(panel);
            Dispatcher.UIThread.RunJobs();
            var frame = window.CaptureRenderedFrame();
            Assert.NotNull(frame);
            var dest = Path.Combine(FindRepoRoot(), "docs", "panel-preview.png");
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            frame!.Save(dest);
            Assert.True(new FileInfo(dest).Length > 20_000);
            Assert.True(CountVividPixels(dest) > 400, "霓虹边框没有铺开");
            var hues = CountHues(dest);
            Assert.True(hues.Red > 20, "缺少赤/红");
            Assert.True(hues.Orange > 20, "缺少橙");
            Assert.True(hues.Green > 20, "缺少绿");
            Assert.True(hues.Cyan > 20, "缺少青");
            Assert.True(hues.Blue > 20, "缺少蓝");
            Assert.True(hues.Purple > 20, "缺少紫");
            todos.Dispose();
            settings.Dispose();
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, true);
        }
    }

    static void InvalidateAll(Control root)
    {
        root.InvalidateVisual();
        foreach (var child in root.GetVisualChildren())
        {
            if (child is Control control)
                InvalidateAll(control);
        }
    }

    static TodoItem Make(string id, string content, DateTimeOffset due, bool completed) => new()
    {
        Id = id,
        Content = content,
        Completed = completed,
        CreatedAt = LocalNoon(2026, 12, 1),
        DueAt = due
    };

    static DateTimeOffset LocalNoon(int year, int month, int day)
    {
        var date = new DateTime(year, month, day, 12, 0, 0, DateTimeKind.Unspecified);
        return new DateTimeOffset(date, TimeZoneInfo.Local.GetUtcOffset(date));
    }

    static Bitmap Wallpaper()
    {
        const int width = 1200;
        const int height = 720;
        using var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        using var sky = new SKPaint
        {
            Shader = SKShader.CreateLinearGradient(
                new SKPoint(0, 0),
                new SKPoint(0, height),
                [new SKColor(18, 28, 58), new SKColor(48, 42, 78), new SKColor(92, 62, 58), new SKColor(16, 18, 28)],
                [0f, 0.45f, 0.72f, 1f],
                SKShaderTileMode.Clamp)
        };
        canvas.DrawRect(0, 0, width, height, sky);
        using var moon = new SKPaint { Color = new SKColor(255, 236, 200, 230), IsAntialias = true };
        canvas.DrawCircle(260, 150, 42, moon);
        using var hill = new SKPaint { Color = new SKColor(18, 22, 34, 180), IsAntialias = true };
        canvas.DrawOval(new SKRect(-80, 520, 700, 860), hill);
        canvas.DrawOval(new SKRect(480, 560, 1300, 900), hill);
        using var typeface = SKTypeface.FromFamilyName("WenQuanYi Micro Hei") ?? SKTypeface.Default;
        using var label = new SKPaint
        {
            Color = new SKColor(255, 255, 255, 220),
            IsAntialias = true,
            TextSize = 16,
            Typeface = typeface
        };
        canvas.DrawText("此电脑", 48, 96, label);
        canvas.DrawText("回收站", 48, 168, label);
        using var bar = new SKPaint { Color = new SKColor(8, 10, 16, 210) };
        canvas.DrawRect(0, height - 42, width, 42, bar);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        var stream = new MemoryStream(data.ToArray());
        return new Bitmap(stream);
    }

    static string Fingerprint(Bitmap bitmap)
    {
        using var stream = new MemoryStream();
        bitmap.Save(stream);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream.ToArray()));
    }

    static (int Red, int Orange, int Green, int Cyan, int Blue, int Purple) CountHues(string path)
    {
        using var bitmap = SKBitmap.Decode(path);
        var red = 0;
        var orange = 0;
        var green = 0;
        var cyan = 0;
        var blue = 0;
        var purple = 0;
        for (var y = 40; y < Math.Min(bitmap.Height, 620); y += 2)
        {
            for (var x = 820; x < bitmap.Width; x += 2)
            {
                var color = bitmap.GetPixel(x, y);
                if (color.Red > 180 && color.Green < 80 && color.Blue < 90)
                    red++;
                else if (color.Red > 190 && color.Green > 90 && color.Green < 190 && color.Blue < 80)
                    orange++;
                else if (color.Green > 160 && color.Red < 140 && color.Blue < 150)
                    green++;
                else if (color.Blue > 170 && color.Green > 150 && color.Red < 90)
                    cyan++;
                else if (color.Blue > 170 && color.Red < 110 && color.Green < 150)
                    blue++;
                else if (color.Red > 90 && color.Blue > 140 && color.Green < 170 && color.Blue > color.Green && color.Red > color.Green * 0.65)
                    purple++;
            }
        }

        return (red, orange, green, cyan, blue, purple);
    }

    static int CountVividPixels(string path)
    {
        using var bitmap = SKBitmap.Decode(path);
        var vivid = 0;
        for (var y = 0; y < bitmap.Height; y += 2)
        {
            for (var x = 0; x < bitmap.Width; x += 2)
            {
                var color = bitmap.GetPixel(x, y);
                var max = Math.Max(color.Red, Math.Max(color.Green, color.Blue));
                var min = Math.Min(color.Red, Math.Min(color.Green, color.Blue));
                if (max > 170 && max - min > 70)
                    vivid++;
            }
        }

        return vivid;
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
