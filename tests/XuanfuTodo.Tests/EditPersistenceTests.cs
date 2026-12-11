using XuanfuTodo.Core;
using XuanfuTodo.ViewModels;
using Xunit;

namespace XuanfuTodo.Tests;

public class EditPersistenceTests
{
    [Fact]
    public void Refresh_keeps_unsaved_edit_open_and_same_view_model()
    {
        var dir = Path.Combine(Path.GetTempPath(), "xuanfu-edit-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var todos = new TodoStore(Path.Combine(dir, "todos.json"), poll: TimeSpan.FromHours(1));
            var settings = new SettingsStore(Path.Combine(dir, "settings.json"), poll: TimeSpan.FromHours(1));
            todos.Add("原始内容");
            var vm = new MainViewModel(todos, settings);
            var item = vm.Rows.OfType<ItemRow>().Single().Item;
            item.BeginEdit();
            item.EditContent = "正在改还没保存";
            item.EditDue = "2026-12-31";

            vm.Refresh();
            vm.Refresh();

            var again = vm.Rows.OfType<ItemRow>().Single().Item;
            Assert.Same(item, again);
            Assert.True(again.IsEditing);
            Assert.Equal("正在改还没保存", again.EditContent);
            Assert.Equal("2026-12-31", again.EditDue);

            todos.Dispose();
            settings.Dispose();
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void CommitEdit_closes_edit_and_shows_saved_content()
    {
        var dir = Path.Combine(Path.GetTempPath(), "xuanfu-edit2-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var todos = new TodoStore(Path.Combine(dir, "todos.json"), poll: TimeSpan.FromHours(1));
            var settings = new SettingsStore(Path.Combine(dir, "settings.json"), poll: TimeSpan.FromHours(1));
            todos.Add("原始内容");
            var vm = new MainViewModel(todos, settings);
            var item = vm.Rows.OfType<ItemRow>().Single().Item;
            item.BeginEdit();
            item.EditContent = "已保存内容";
            item.SaveEdit();

            var again = vm.Rows.OfType<ItemRow>().Single().Item;
            Assert.False(again.IsEditing);
            Assert.Equal("已保存内容", again.Content);
            Assert.NotSame(item, again);

            todos.Dispose();
            settings.Dispose();
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Cancel_then_refresh_stays_closed()
    {
        var dir = Path.Combine(Path.GetTempPath(), "xuanfu-edit3-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var todos = new TodoStore(Path.Combine(dir, "todos.json"), poll: TimeSpan.FromHours(1));
            var settings = new SettingsStore(Path.Combine(dir, "settings.json"), poll: TimeSpan.FromHours(1));
            todos.Add("原始内容");
            var vm = new MainViewModel(todos, settings);
            var item = vm.Rows.OfType<ItemRow>().Single().Item;
            item.BeginEdit();
            item.EditContent = "不要了";
            item.CancelEditCommand.Execute(null);
            Assert.False(item.IsEditing);

            vm.Refresh();
            var again = vm.Rows.OfType<ItemRow>().Single().Item;
            Assert.False(again.IsEditing);
            Assert.Equal("原始内容", again.Content);

            todos.Dispose();
            settings.Dispose();
        }
        finally
        {
            if (Directory.Exists(dir))
                Directory.Delete(dir, true);
        }
    }
}
