using XuanfuTodo.Core;
using Xunit;

namespace XuanfuTodo.Tests;

public class TodoKindsTests
{
    static DateTimeOffset Local(int year, int month, int day, int hour, int minute)
    {
        var date = new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Unspecified);
        return new DateTimeOffset(date, TimeZoneInfo.Local.GetUtcOffset(date));
    }

    static AppSettings Settings(bool hideBefore = true) => new()
    {
        CategoriesVisible = true,
        CompletedMode = CompletedDisplayMode.GrayStrike,
        HideWindowBeforeStart = hideBefore
    };

    [Fact]
    public void Missing_kind_stays_a_dated_todo_and_is_not_dropped()
    {
        var now = Local(2026, 12, 10, 12, 0);
        var item = new TodoItem
        {
            Id = "old",
            Content = "旧数据",
            Kind = null,
            DueAt = Local(2026, 12, 9, 0, 0),
            CreatedAt = Local(2026, 12, 1, 8, 0)
        };
        Assert.Equal(TodoSchedule.Dated, TodoSchedule.CanonicalKind(item.Kind));
        var groups = TodoGrouping.Build([item], Settings(), now);
        Assert.Equal("已过期", Assert.Single(groups).Title);
        Assert.Equal("旧数据", groups[0].Items[0].Content);
        Assert.True(TodoSchedule.IsAlert(item, now));
    }

    [Fact]
    public void Dated_today_week_and_later_keep_their_groups()
    {
        var now = Local(2026, 12, 10, 12, 0);
        var items = new List<TodoItem>
        {
            Dated("today", "今天的", Local(2026, 12, 10, 0, 0)),
            Dated("week", "本周的", Local(2026, 12, 12, 0, 0)),
            Dated("later", "以后的", Local(2026, 12, 20, 0, 0))
        };
        var titles = TodoGrouping.Build(items, Settings(), now).Select(group => group.Title).ToArray();
        Assert.Equal(new[] { "今天", "本周", "以后" }, titles);
        Assert.False(TodoSchedule.IsAlert(items[0], now));
    }

    [Fact]
    public void Daily_completion_resets_after_local_midnight_without_adding_an_item()
    {
        var yesterday = Local(2026, 12, 9, 21, 0);
        var item = new TodoItem
        {
            Id = "day",
            Content = "吃药",
            Kind = "每天",
            Completed = true,
            CompletedOn = "2026-12-09",
            CreatedAt = yesterday
        };
        var items = new List<TodoItem> { item };
        Assert.True(TodoSchedule.Rollover(items, Local(2026, 12, 10, 0, 5)));
        Assert.Single(items);
        Assert.False(item.Completed);
        Assert.Null(item.CompletedOn);
        Assert.False(TodoSchedule.Rollover(items, Local(2026, 12, 10, 8, 0)));
    }

    [Fact]
    public void Daily_completed_today_stays_completed()
    {
        var now = Local(2026, 12, 10, 15, 0);
        var item = new TodoItem { Id = "day", Content = "吃药", Kind = "daily", CreatedAt = now };
        TodoSchedule.SetCompleted(item, true, now);
        Assert.Equal("2026-12-10", item.CompletedOn);
        Assert.False(TodoSchedule.Rollover([item], now));
        Assert.True(item.Completed);
        var groups = TodoGrouping.Build([item], Settings(), now);
        Assert.Equal("每天", Assert.Single(groups).Title);
        Assert.False(TodoSchedule.IsAlert(item, now));
    }

    [Fact]
    public void Window_hides_before_start_uses_neon_inside_and_alerts_after()
    {
        var item = new TodoItem
        {
            Id = "slot",
            Content = "开会",
            Kind = "window",
            WindowStart = "14:00",
            WindowEnd = "16:00",
            CreatedAt = Local(2026, 12, 10, 8, 0)
        };

        var before = Local(2026, 12, 10, 13, 59);
        Assert.Empty(TodoGrouping.Build([item], Settings(), before));
        Assert.False(TodoSchedule.IsAlert(item, before));

        var inside = Local(2026, 12, 10, 14, 0);
        var during = TodoGrouping.Build([item], Settings(), inside);
        Assert.Equal("时段", Assert.Single(during).Title);
        Assert.False(TodoSchedule.IsAlert(item, inside));

        var after = Local(2026, 12, 10, 16, 0);
        var expired = TodoGrouping.Build([item], Settings(), after);
        Assert.Equal("已过期", Assert.Single(expired).Title);
        Assert.True(TodoSchedule.IsAlert(item, after));

        TodoSchedule.SetCompleted(item, true, after);
        Assert.False(TodoSchedule.IsAlert(item, after));
        Assert.Equal("时段", Assert.Single(TodoGrouping.Build([item], Settings(), after)).Title);
    }

    [Fact]
    public void Dated_same_day_window_is_active_then_alerts()
    {
        var item = new TodoItem
        {
            Id = "call",
            Content = "打电话",
            Kind = "window",
            WindowStart = "2026-12-11 14:00",
            WindowEnd = "2026-12-11 16:00",
            CreatedAt = Local(2026, 12, 11, 8, 0)
        };

        Assert.Equal(WindowPhase.Hidden, TodoSchedule.GetWindowPhase(item, Local(2026, 12, 11, 13, 0)));
        Assert.Equal(WindowPhase.Active, TodoSchedule.GetWindowPhase(item, Local(2026, 12, 11, 15, 0)));
        Assert.Equal(WindowPhase.Expired, TodoSchedule.GetWindowPhase(item, Local(2026, 12, 11, 16, 0)));
        Assert.False(TodoSchedule.IsRepeating(item));
        Assert.Equal("时段", Assert.Single(TodoGrouping.Build([item], Settings(), Local(2026, 12, 11, 15, 0))).Title);
        Assert.Equal("已过期", Assert.Single(TodoGrouping.Build([item], Settings(), Local(2026, 12, 11, 17, 0))).Title);
        Assert.True(TodoSchedule.IsAlert(item, Local(2026, 12, 11, 17, 0)));
    }

    [Fact]
    public void Cross_midnight_dated_window_stays_active_and_does_not_rollover()
    {
        var item = new TodoItem
        {
            Id = "shift",
            Content = "值班",
            Kind = "window",
            WindowStart = "2026-12-11 15:00",
            WindowEnd = "2026-12-12 15:00",
            CreatedAt = Local(2026, 12, 11, 8, 0)
        };

        Assert.Equal(WindowPhase.Active, TodoSchedule.GetWindowPhase(item, Local(2026, 12, 11, 23, 30)));
        Assert.Equal(WindowPhase.Active, TodoSchedule.GetWindowPhase(item, Local(2026, 12, 12, 0, 5)));
        Assert.Equal(WindowPhase.Active, TodoSchedule.GetWindowPhase(item, Local(2026, 12, 12, 14, 59)));
        Assert.Equal(WindowPhase.Expired, TodoSchedule.GetWindowPhase(item, Local(2026, 12, 12, 15, 0)));
        Assert.False(TodoSchedule.IsAlert(item, Local(2026, 12, 12, 0, 5)));

        TodoSchedule.SetCompleted(item, true, Local(2026, 12, 11, 20, 0));
        Assert.Null(item.CompletedOn);
        Assert.False(TodoSchedule.Rollover([item], Local(2026, 12, 12, 0, 1)));
        Assert.True(item.Completed);
    }

    [Fact]
    public void Date_only_window_runs_from_start_midnight_through_end_day()
    {
        var item = new TodoItem
        {
            Id = "trip",
            Content = "出差准备",
            Kind = "window",
            WindowStart = "2026-12-11",
            WindowEnd = "2026-12-12",
            CreatedAt = Local(2026, 12, 10, 8, 0)
        };

        Assert.Equal(WindowPhase.Hidden, TodoSchedule.GetWindowPhase(item, Local(2026, 12, 10, 23, 0)));
        Assert.Equal(WindowPhase.Active, TodoSchedule.GetWindowPhase(item, Local(2026, 12, 11, 0, 0)));
        Assert.Equal(WindowPhase.Active, TodoSchedule.GetWindowPhase(item, Local(2026, 12, 12, 23, 59)));
        Assert.Equal(WindowPhase.Expired, TodoSchedule.GetWindowPhase(item, Local(2026, 12, 13, 0, 0)));
        Assert.False(TodoSchedule.IsRepeating(item));
    }

    [Fact]
    public void Iso_T_separator_parses_as_dated_window()
    {
        var item = new TodoItem
        {
            Id = "iso",
            Content = "ISO",
            Kind = "window",
            WindowStart = "2026-12-11T14:00",
            WindowEnd = "2026-12-11T16:00",
            CreatedAt = Local(2026, 12, 11, 8, 0)
        };
        Assert.Equal(WindowPhase.Active, TodoSchedule.GetWindowPhase(item, Local(2026, 12, 11, 15, 0)));
        Assert.Contains("12月11日", TodoSchedule.DescribeWindow(item));
    }

    [Fact]
    public void Hide_before_start_switch_shows_upcoming_window_without_alert()
    {
        var item = new TodoItem
        {
            Id = "soon",
            Content = "还没开始",
            Kind = "window",
            WindowStart = "18:00",
            WindowEnd = "19:00",
            CreatedAt = Local(2026, 12, 10, 8, 0)
        };
        var before = Local(2026, 12, 10, 15, 0);
        Assert.Empty(TodoGrouping.Build([item], Settings(hideBefore: true), before));

        var shown = TodoGrouping.Build([item], Settings(hideBefore: false), before);
        Assert.Equal("时段", Assert.Single(shown).Title);
        Assert.Equal("还没开始", shown[0].Items[0].Content);
        Assert.False(TodoSchedule.IsAlert(item, before));
        Assert.Equal(WindowPhase.Hidden, TodoSchedule.GetWindowPhase(item, before));
    }

    [Fact]
    public void Hide_before_start_also_applies_to_dated_windows()
    {
        var item = new TodoItem
        {
            Id = "future",
            Content = "明天的会",
            Kind = "window",
            WindowStart = "2026-12-12 10:00",
            WindowEnd = "2026-12-12 11:00",
            CreatedAt = Local(2026, 12, 11, 8, 0)
        };
        var now = Local(2026, 12, 11, 15, 0);
        Assert.Empty(TodoGrouping.Build([item], Settings(hideBefore: true), now));
        var shown = TodoGrouping.Build([item], Settings(hideBefore: false), now);
        Assert.Equal("时段", Assert.Single(shown).Title);
        Assert.False(TodoSchedule.IsAlert(item, now));
    }

    [Fact]
    public void Clock_only_window_still_rolls_over_after_midnight()
    {
        var item = new TodoItem
        {
            Id = "slot",
            Content = "开会",
            Kind = "window",
            WindowStart = "14:00",
            WindowEnd = "16:00",
            CreatedAt = Local(2026, 12, 10, 8, 0)
        };
        TodoSchedule.SetCompleted(item, true, Local(2026, 12, 10, 15, 0));
        Assert.Equal("2026-12-10", item.CompletedOn);
        Assert.True(TodoSchedule.IsRepeating(item));
        Assert.True(TodoSchedule.Rollover([item], Local(2026, 12, 11, 0, 1)));
        Assert.False(item.Completed);
        Assert.Null(item.CompletedOn);
    }

    [Fact]
    public void Dated_overdue_alerts_until_completed()
    {
        var now = Local(2026, 12, 10, 12, 0);
        var item = Dated("late", "交电费", Local(2026, 12, 9, 0, 0));
        Assert.True(TodoSchedule.IsAlert(item, now));
        TodoSchedule.SetCompleted(item, true, now);
        Assert.False(TodoSchedule.IsAlert(item, now));
        Assert.Null(item.CompletedOn);
    }

    [Fact]
    public void Groups_follow_the_agreed_order_and_time_sort()
    {
        var now = Local(2026, 12, 10, 15, 0);
        var items = new List<TodoItem>
        {
            Dated("later", "以后", Local(2026, 12, 20, 0, 0)),
            new()
            {
                Id = "daily",
                Content = "每天",
                Kind = "daily",
                CreatedAt = Local(2026, 12, 1, 9, 0)
            },
            Dated("today-late", "今天下午", Local(2026, 12, 10, 18, 0)),
            Dated("today-early", "今天早上", Local(2026, 12, 10, 8, 0)),
            Dated("overdue", "过期", Local(2026, 12, 8, 0, 0)),
            new()
            {
                Id = "active",
                Content = "正在开",
                Kind = "window",
                WindowStart = "14:00",
                WindowEnd = "16:00",
                CreatedAt = now
            },
            new()
            {
                Id = "missed",
                Content = "错过了",
                Kind = "window",
                WindowStart = "09:00",
                WindowEnd = "10:00",
                CreatedAt = now
            },
            new()
            {
                Id = "hidden",
                Content = "还没开始",
                Kind = "window",
                WindowStart = "18:00",
                WindowEnd = "19:00",
                CreatedAt = now
            },
            Dated("week", "本周", Local(2026, 12, 12, 0, 0))
        };

        var groups = TodoGrouping.Build(items, Settings(), now);
        Assert.Equal(new[] { "已过期", "时段", "今天", "每天", "本周", "以后" }, groups.Select(group => group.Title).ToArray());
        Assert.Equal(new[] { "过期", "错过了" }, groups[0].Items.Select(item => item.Content).ToArray());
        Assert.Equal("正在开", groups[1].Items[0].Content);
        Assert.Equal(new[] { "今天早上", "今天下午" }, groups[2].Items.Select(item => item.Content).ToArray());
        Assert.DoesNotContain(groups.SelectMany(group => group.Items), item => item.Content == "还没开始");
    }

    [Fact]
    public void Upcoming_dated_window_sorts_inside_window_group_when_shown()
    {
        var now = Local(2026, 12, 11, 10, 0);
        var items = new List<TodoItem>
        {
            new()
            {
                Id = "later-slot",
                Content = "晚一点",
                Kind = "window",
                WindowStart = "2026-12-11 18:00",
                WindowEnd = "2026-12-11 19:00",
                CreatedAt = now
            },
            new()
            {
                Id = "active",
                Content = "正在",
                Kind = "window",
                WindowStart = "2026-12-11 09:00",
                WindowEnd = "2026-12-11 12:00",
                CreatedAt = now
            }
        };
        var groups = TodoGrouping.Build(items, Settings(hideBefore: false), now);
        Assert.Equal("时段", Assert.Single(groups).Title);
        Assert.Equal(new[] { "正在", "晚一点" }, groups[0].Items.Select(item => item.Content).ToArray());
        Assert.False(TodoSchedule.IsAlert(items[0], now));
    }

    [Fact]
    public void Store_rollover_rewrites_the_same_daily_item()
    {
        var dir = Path.Combine(Path.GetTempPath(), "xuanfu-kind-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "todos.json");
            var store = new TodoStore(path, poll: TimeSpan.FromHours(1));
            store.Clock = () => Local(2026, 12, 9, 21, 0);
            var added = store.Add("吃药");
            Assert.NotNull(added);
            store.TryUpdate(doc =>
            {
                var item = doc.Items.Single();
                item.Kind = "daily";
                TodoSchedule.SetCompleted(item, true, Local(2026, 12, 9, 21, 0));
            });
            var countBefore = store.Document.Items.Count;
            Assert.True(store.Rollover(Local(2026, 12, 10, 0, 1)));
            Assert.Equal(countBefore, store.Document.Items.Count);
            Assert.False(store.Document.Items.Single().Completed);
            var text = File.ReadAllText(path);
            Assert.Contains("吃药", text);
            Assert.Contains("\"completed\": false", text);
            store.Dispose();
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    static TodoItem Dated(string id, string content, DateTimeOffset due) => new()
    {
        Id = id,
        Content = content,
        Kind = "dated",
        DueAt = due,
        CreatedAt = Local(2026, 12, 1, 8, 0)
    };
}
