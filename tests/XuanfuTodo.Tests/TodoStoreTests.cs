using System.Text;
using System.Text.Json;
using XuanfuTodo.Core;
using Xunit;

namespace XuanfuTodo.Tests;

public class TodoStoreTests
{
    static string TempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "xuanfu-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    static TodoStore OpenTodos(string dir, string? json = null)
    {
        var path = Path.Combine(dir, "todos.json");
        if (json != null)
            File.WriteAllText(path, json, new UTF8Encoding(false));
        return new TodoStore(path, debounce: TimeSpan.FromMilliseconds(40), poll: TimeSpan.FromMilliseconds(120));
    }

    [Fact]
    public void Roundtrip_keeps_chinese_and_writes_utf8_without_bom()
    {
        var dir = TempDir();
        try
        {
            var store = OpenTodos(dir);
            store.Clock = () => new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.FromHours(8));
            var due = new DateTimeOffset(2026, 12, 10, 0, 0, 0, TimeSpan.FromHours(8));
            var added = store.Add("买牛奶", due, "work");
            Assert.NotNull(added);
            Assert.False(File.Exists(Path.Combine(dir, "todos.json.tmp")));

            var bytes = File.ReadAllBytes(store.FilePath);
            Assert.False(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF);
            var text = File.ReadAllText(store.FilePath);
            Assert.Contains("买牛奶", text);

            var again = OpenTodos(dir);
            var item = Assert.Single(again.Document.Items);
            Assert.Equal("买牛奶", item.Content);
            Assert.Equal(added!.Id, item.Id);
            Assert.False(item.Completed);
            Assert.Equal("work", item.CategoryId);
            Assert.Equal(due, item.DueAt);
            Assert.True(again.Document.Revision >= 1);
            store.Dispose();
            again.Dispose();
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Extension_fields_and_comments_survive_a_save()
    {
        var dir = TempDir();
        try
        {
            var json = """
            {
              "version": 1,
              "revision": 2,
              "note": "agent",
              "items": [
                {
                  "id": "a",
                  "content": "写说明",
                  "completed": false,
                  "createdAt": "2026-12-10T08:00:00+08:00",
                  "dueAt": "2026-12-10",
                  "categoryId": null,
                  "pin": true
                }
              ]
            }
            """;
            var store = OpenTodos(dir, json);
            Assert.Equal("agent", store.Document.Extra?["note"].GetString());
            Assert.True(store.Document.Items[0].Extra?["pin"].GetBoolean());
            Assert.Equal(new DateTime(2026, 12, 10), store.Document.Items[0].DueAt!.Value.ToLocalTime().Date);
            store.SetCompleted("a", true);
            var saved = File.ReadAllText(store.FilePath);
            Assert.Contains("\"note\": \"agent\"", saved);
            Assert.Contains("\"pin\": true", saved);
            Assert.Contains("\"completed\": true", saved);
            store.Dispose();
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Bare_array_and_trailing_comma_can_be_read()
    {
        var dir = TempDir();
        try
        {
            var json = """
            [
              { "content": "从数组来", "completed": false, }
            ]
            """;
            var store = OpenTodos(dir, json);
            var item = Assert.Single(store.Document.Items);
            Assert.Equal("从数组来", item.Content);
            Assert.False(string.IsNullOrWhiteSpace(item.Id));
            store.Dispose();
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Corrupt_file_is_not_overwritten()
    {
        var dir = TempDir();
        try
        {
            var path = Path.Combine(dir, "todos.json");
            File.WriteAllText(path, "{");
            var store = new TodoStore(path, debounce: TimeSpan.FromMilliseconds(40), poll: TimeSpan.FromHours(1));
            Assert.False(string.IsNullOrWhiteSpace(store.LastError));
            Assert.Null(store.Add("不要覆盖"));
            Assert.Equal("{", File.ReadAllText(path));
            store.Dispose();
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Own_save_does_not_look_like_an_external_edit()
    {
        var dir = TempDir();
        try
        {
            var store = OpenTodos(dir);
            var reloads = 0;
            store.Reloaded += () => Interlocked.Increment(ref reloads);
            store.Add("自己写的");
            Thread.Sleep(500);
            Assert.Equal(0, Volatile.Read(ref reloads));
            Assert.Equal("自己写的", store.Document.Items[0].Content);
            store.Dispose();
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task External_edit_reloads_the_list()
    {
        var dir = TempDir();
        try
        {
            var store = OpenTodos(dir);
            store.Add("旧事项");
            var reloaded = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            store.Reloaded += () => reloaded.TrySetResult(true);
            var doc = JsonSerializer.Deserialize<TodoDocument>(File.ReadAllText(store.FilePath), TodoJson.Options)!;
            doc.Items[0].Content = "Agent 改过";
            doc.Items[0].Completed = true;
            doc.Revision++;
            AtomicFile.WriteUtf8(store.FilePath, TodoJson.Serialize(doc));
            var done = await Task.WhenAny(reloaded.Task, Task.Delay(5000));
            Assert.Same(reloaded.Task, done);
            Assert.Equal("Agent 改过", store.Document.Items[0].Content);
            Assert.True(store.Document.Items[0].Completed);
            store.Dispose();
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Settings_roundtrip_and_chinese_completed_mode()
    {
        var dir = TempDir();
        try
        {
            var path = Path.Combine(dir, "settings.json");
            File.WriteAllText(path, """
            {
              "version": 1,
              "completedMode": "移到底部",
              "neonEnabled": false,
              "customCategories": [ { "id": "work", "name": "工作", "color": "#fff" } ]
            }
            """);
            var store = new SettingsStore(path, debounce: TimeSpan.FromMilliseconds(40), poll: TimeSpan.FromHours(1));
            Assert.Equal(CompletedDisplayMode.MoveToBottom, store.Document.CompletedMode);
            Assert.False(store.Document.NeonEnabled);
            Assert.Equal("工作", store.Document.CustomCategories[0].Name);
            Assert.Equal("#fff", store.Document.CustomCategories[0].Extra?["color"].GetString());
            store.TryUpdate(doc => doc.CompletedMode = CompletedDisplayMode.Hide);
            var again = TodoJson.TryReadSettings(File.ReadAllText(path), out var saved, out var error);
            Assert.True(again, error);
            Assert.Equal(CompletedDisplayMode.Hide, saved!.CompletedMode);
            Assert.Equal("#fff", saved.CustomCategories[0].Extra?["color"].GetString());
            store.Dispose();
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Writable_directory_probe()
    {
        var dir = TempDir();
        try
        {
            Assert.Null(WritableDirectory.Probe(dir));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Unwritable_directory_is_reported()
    {
        if (!OperatingSystem.IsLinux())
            return;
        var dir = TempDir();
        try
        {
            var chmod = System.Diagnostics.Process.Start("chmod", "a-w " + dir)!;
            chmod.WaitForExit();
            Assert.Equal(0, chmod.ExitCode);
            Assert.False(string.IsNullOrWhiteSpace(WritableDirectory.Probe(dir)));
        }
        finally
        {
            System.Diagnostics.Process.Start("chmod", "u+w " + dir)!.WaitForExit();
            Directory.Delete(dir, true);
        }
    }
}
