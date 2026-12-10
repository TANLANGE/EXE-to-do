using System.Globalization;

namespace XuanfuTodo.Core;

public enum WindowPhase
{
    Hidden,
    Active,
    Expired
}

public enum ScheduleGroup
{
    Hidden,
    Alert,
    Window,
    Today,
    Daily,
    ThisWeek,
    Later,
    Custom
}

public static class TodoSchedule
{
    public const string Dated = "dated";
    public const string Daily = "daily";
    public const string Window = "window";

    public static string CanonicalKind(string? kind)
    {
        var text = (kind ?? "").Trim();
        var key = text.ToLowerInvariant();
        return key switch
        {
            "" or "dated" or "date" or "day" or "特定日子" or "指定日期" => Dated,
            "daily" or "everyday" or "每天" or "每日" => Daily,
            "window" or "slot" or "time" or "时间段" or "时段" => Window,
            _ => Dated
        };
    }

    public static bool IsRepeating(TodoItem item) =>
        CanonicalKind(item.Kind) is Daily or Window;

    public static bool TryParseClock(string? text, out TimeSpan time)
    {
        time = default;
        if (string.IsNullOrWhiteSpace(text))
            return false;
        return TimeSpan.TryParseExact(
            text.Trim(),
            ["h\\:mm", "hh\\:mm", "h\\:mm\\:ss", "hh\\:mm\\:ss"],
            CultureInfo.InvariantCulture,
            out time);
    }

    public static string FormatClock(TimeSpan time) =>
        $"{(int)time.TotalHours:00}:{time.Minutes:00}";

    public static string TodayString(DateTimeOffset now) =>
        now.ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static WindowPhase GetWindowPhase(TodoItem item, DateTimeOffset now)
    {
        if (!TryParseClock(item.WindowStart, out var start) || !TryParseClock(item.WindowEnd, out var end) || end <= start)
            return WindowPhase.Expired;
        var clock = now.ToLocalTime().TimeOfDay;
        if (clock < start)
            return WindowPhase.Hidden;
        if (clock < end)
            return WindowPhase.Active;
        return WindowPhase.Expired;
    }

    public static bool IsShown(TodoItem item, DateTimeOffset now)
    {
        if (CanonicalKind(item.Kind) != Window)
            return true;
        return GetWindowPhase(item, now) != WindowPhase.Hidden;
    }

    public static bool IsAlert(TodoItem item, DateTimeOffset now)
    {
        if (item.Completed)
            return false;
        var kind = CanonicalKind(item.Kind);
        if (kind == Window)
            return GetWindowPhase(item, now) == WindowPhase.Expired;
        if (kind == Daily)
            return false;
        return CategoryClassifier.Classify(item.DueAt, now) == TimeBucket.Overdue;
    }

    public static bool Rollover(IEnumerable<TodoItem> items, DateTimeOffset now)
    {
        var today = TodayString(now);
        var changed = false;
        foreach (var item in items)
        {
            if (!IsRepeating(item) || !item.Completed)
                continue;
            if (string.Equals(item.CompletedOn, today, StringComparison.Ordinal))
                continue;
            item.Completed = false;
            item.CompletedOn = null;
            changed = true;
        }

        return changed;
    }

    public static void SetCompleted(TodoItem item, bool completed, DateTimeOffset now)
    {
        item.Completed = completed;
        if (!IsRepeating(item))
            return;
        item.CompletedOn = completed ? TodayString(now) : null;
    }

    public static ScheduleGroup ClassifyGroup(TodoItem item, AppSettings settings, DateTimeOffset now)
    {
        if (!IsShown(item, now))
            return ScheduleGroup.Hidden;
        if (IsAlert(item, now))
            return ScheduleGroup.Alert;

        var kind = CanonicalKind(item.Kind);
        if (kind == Window)
            return ScheduleGroup.Window;
        if (kind == Daily)
            return ScheduleGroup.Daily;

        if (item.CategoryId != null
            && settings.CustomCategories.Any(category => category.Id == item.CategoryId))
            return ScheduleGroup.Custom;

        return CategoryClassifier.Classify(item.DueAt, now) switch
        {
            TimeBucket.Overdue => ScheduleGroup.Alert,
            TimeBucket.Today => ScheduleGroup.Today,
            TimeBucket.ThisWeek => ScheduleGroup.ThisWeek,
            _ => ScheduleGroup.Later
        };
    }

    public static (DateTimeOffset Moment, DateTimeOffset Created, string Id) SortKey(TodoItem item, DateTimeOffset now)
    {
        if (CanonicalKind(item.Kind) == Window && TryParseClock(item.WindowStart, out var start))
        {
            var local = now.ToLocalTime();
            var moment = new DateTimeOffset(local.Date.Add(start), local.Offset);
            return (moment, item.CreatedAt, item.Id);
        }

        if (item.DueAt != null)
            return (item.DueAt.Value, item.CreatedAt, item.Id);
        return (DateTimeOffset.MaxValue, item.CreatedAt, item.Id);
    }
}
