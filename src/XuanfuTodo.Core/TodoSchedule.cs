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

public enum WindowBoundKind
{
    Clock,
    DateTime,
    Date
}

public readonly record struct WindowBound(WindowBoundKind Kind, DateTimeOffset Absolute, TimeSpan Clock);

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

    public static bool IsClockOnlyWindow(TodoItem item) =>
        TryParseWindowBound(item.WindowStart, out var start)
        && TryParseWindowBound(item.WindowEnd, out var end)
        && start.Kind == WindowBoundKind.Clock
        && end.Kind == WindowBoundKind.Clock;

    public static bool IsRepeating(TodoItem item)
    {
        var kind = CanonicalKind(item.Kind);
        if (kind == Daily)
            return true;
        if (kind == Window)
            return IsClockOnlyWindow(item);
        return false;
    }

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

    static readonly string[] DateTimeFormats =
    [
        "yyyy-MM-dd HH:mm",
        "yyyy-MM-dd H:mm",
        "yyyy-MM-dd HH:mm:ss",
        "yyyy-MM-ddTHH:mm",
        "yyyy-MM-ddTHH:mm:ss",
        "yyyy/M/d H:mm",
        "yyyy/M/d HH:mm",
        "yyyy/MM/dd HH:mm",
        "yyyy.M.d H:mm",
        "yyyy.M.d HH:mm"
    ];

    static readonly string[] DateOnlyFormats =
    [
        "yyyy-MM-dd",
        "yyyy/M/d",
        "yyyy/MM/dd",
        "yyyy.M.d"
    ];

    public static bool TryParseWindowBound(string? text, out WindowBound bound)
    {
        bound = default;
        if (string.IsNullOrWhiteSpace(text))
            return false;
        var raw = text.Trim();
        if (TryParseClock(raw, out var clock))
        {
            bound = new WindowBound(WindowBoundKind.Clock, default, clock);
            return true;
        }

        if (DateTime.TryParseExact(raw, DateTimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dateTime))
        {
            var unspecified = DateTime.SpecifyKind(dateTime, DateTimeKind.Unspecified);
            var absolute = new DateTimeOffset(unspecified, TimeZoneInfo.Local.GetUtcOffset(unspecified));
            bound = new WindowBound(WindowBoundKind.DateTime, absolute, absolute.TimeOfDay);
            return true;
        }

        if (DateTime.TryParseExact(raw, DateOnlyFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dateOnly))
        {
            var midnight = DateTime.SpecifyKind(dateOnly.Date, DateTimeKind.Unspecified);
            var absolute = new DateTimeOffset(midnight, TimeZoneInfo.Local.GetUtcOffset(midnight));
            bound = new WindowBound(WindowBoundKind.Date, absolute, TimeSpan.Zero);
            return true;
        }

        return false;
    }

    public static string FormatWindowBound(WindowBound bound) => bound.Kind switch
    {
        WindowBoundKind.Clock => FormatClock(bound.Clock),
        WindowBoundKind.Date => bound.Absolute.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        _ => bound.Absolute.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
    };

    public static bool TryResolveWindow(
        TodoItem item,
        DateTimeOffset now,
        out DateTimeOffset start,
        out DateTimeOffset end,
        out bool repeating)
    {
        start = default;
        end = default;
        repeating = false;
        if (!TryParseWindowBound(item.WindowStart, out var startBound)
            || !TryParseWindowBound(item.WindowEnd, out var endBound))
            return false;

        if (startBound.Kind == WindowBoundKind.Clock && endBound.Kind == WindowBoundKind.Clock)
        {
            if (endBound.Clock <= startBound.Clock)
                return false;
            var local = now.ToLocalTime();
            start = new DateTimeOffset(local.Date.Add(startBound.Clock), local.Offset);
            end = new DateTimeOffset(local.Date.Add(endBound.Clock), local.Offset);
            repeating = true;
            return true;
        }

        if (startBound.Kind == WindowBoundKind.Clock || endBound.Kind == WindowBoundKind.Clock)
            return false;

        start = startBound.Absolute;
        end = endBound.Kind == WindowBoundKind.Date
            ? endBound.Absolute.AddDays(1)
            : endBound.Absolute;
        if (end <= start)
            return false;
        repeating = false;
        return true;
    }

    public static WindowPhase GetWindowPhase(TodoItem item, DateTimeOffset now)
    {
        if (!TryResolveWindow(item, now, out var start, out var end, out _))
            return WindowPhase.Expired;
        if (now < start)
            return WindowPhase.Hidden;
        if (now < end)
            return WindowPhase.Active;
        return WindowPhase.Expired;
    }

    public static bool IsShown(TodoItem item, AppSettings settings, DateTimeOffset now)
    {
        if (CanonicalKind(item.Kind) != Window)
            return true;
        var phase = GetWindowPhase(item, now);
        if (phase != WindowPhase.Hidden)
            return true;
        return !settings.HideWindowBeforeStart;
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
        {
            item.CompletedOn = null;
            return;
        }

        item.CompletedOn = completed ? TodayString(now) : null;
    }

    public static ScheduleGroup ClassifyGroup(TodoItem item, AppSettings settings, DateTimeOffset now)
    {
        if (!IsShown(item, settings, now))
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
        if (CanonicalKind(item.Kind) == Window
            && TryResolveWindow(item, now, out var start, out _, out _))
            return (start, item.CreatedAt, item.Id);

        if (item.DueAt != null)
            return (item.DueAt.Value, item.CreatedAt, item.Id);
        return (DateTimeOffset.MaxValue, item.CreatedAt, item.Id);
    }

    public static string DescribeWindow(TodoItem item)
    {
        if (!TryParseWindowBound(item.WindowStart, out var start)
            || !TryParseWindowBound(item.WindowEnd, out var end))
            return "";

        if (start.Kind == WindowBoundKind.Clock && end.Kind == WindowBoundKind.Clock)
            return FormatClock(start.Clock) + "–" + FormatClock(end.Clock);

        return FormatBoundLabel(start) + "–" + FormatBoundLabel(end);
    }

    static string FormatBoundLabel(WindowBound bound) => bound.Kind switch
    {
        WindowBoundKind.Date => bound.Absolute.ToLocalTime().ToString("M月d日", CultureInfo.InvariantCulture),
        WindowBoundKind.DateTime => bound.Absolute.ToLocalTime().ToString("M月d日 HH:mm", CultureInfo.InvariantCulture),
        _ => FormatClock(bound.Clock)
    };
}
