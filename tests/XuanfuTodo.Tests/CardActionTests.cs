using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using XuanfuTodo.Core;
using XuanfuTodo.ViewModels;
using XuanfuTodo.Views;
using Xunit;

namespace XuanfuTodo.Tests;

public class CardActionTests
{
    [AvaloniaFact]
    public void Edit_and_delete_stay_available_when_the_pointer_moves_onto_them()
    {
        var dir = Path.Combine(Path.GetTempPath(), "xuanfu-card-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var todos = new TodoStore(Path.Combine(dir, "todos.json"), poll: TimeSpan.FromHours(1));
            var settings = new SettingsStore(Path.Combine(dir, "settings.json"), poll: TimeSpan.FromHours(1));
            todos.Add("给 Alex 准备安装包");
            var vm = new MainViewModel(todos, settings);
            var card = new TodoCard
            {
                DataContext = vm.Rows.OfType<ItemRow>().Single().Item,
                Width = 360,
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch
            };
            var window = new Window
            {
                Width = 400,
                Height = 180,
                Content = card,
                Background = Avalonia.Media.Brushes.Black
            };
            window.Show();
            Dispatcher.UIThread.RunJobs();

            var edit = Button(card, "改");
            var delete = Button(card, "删");
            var complete = card.GetVisualDescendants().OfType<Button>().First(button => button.MinHeight >= 44);
            Assert.True(edit.MinWidth >= 44 && edit.MinHeight >= 40);
            Assert.True(delete.MinWidth >= 44 && delete.MinHeight >= 40);
            Assert.True(complete.MinWidth >= 44 && complete.MinHeight >= 44);
            Assert.False(card.ActionsOpen);

            window.MouseMove(Center(card, window));
            Dispatcher.UIThread.RunJobs();
            Assert.True(card.ActionsOpen);

            window.MouseMove(Center(edit, window));
            Dispatcher.UIThread.RunJobs();
            Assert.True(card.ActionsOpen);
            Assert.True(edit.IsHitTestVisible);

            window.MouseMove(Center(delete, window));
            Dispatcher.UIThread.RunJobs();
            Assert.True(card.ActionsOpen);
            Assert.True(delete.IsHitTestVisible);

            window.MouseMove(new Point(2, 2));
            Dispatcher.UIThread.RunJobs();
            Assert.False(card.ActionsOpen);

            todos.Dispose();
            settings.Dispose();
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, true);
        }
    }

    static Button Button(Control root, string content) =>
        root.GetVisualDescendants().OfType<Button>().First(button => button.Content as string == content);

    static Point Center(Control control, Visual relativeTo)
    {
        var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), relativeTo);
        Assert.NotNull(point);
        return point!.Value;
    }
}
