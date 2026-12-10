namespace XuanfuTodo.Core;

public static class CategoryClassifier
{
    /// <summary>
    /// 按本地日历日归类，不按小时。一周从周一开始，周日结束。
    /// 没有截止时间时归到「以后」。今天单独成组，不算进「本周」。
    /// </summary>
    public static TimeBucket Classify(DateTimeOffset? dueAt, DateTimeOffset now)
    {
        if (dueAt == null)
            return TimeBucket.Later;

        var today = now.ToLocalTime().Date;
        var due = dueAt.Value.ToLocalTime().Date;
        if (due < today)
            return TimeBucket.Overdue;
        if (due == today)
            return TimeBucket.Today;

        var daysUntilSunday = ((int)DayOfWeek.Sunday - (int)today.DayOfWeek + 7) % 7;
        var endOfWeek = today.AddDays(daysUntilSunday);
        if (due <= endOfWeek)
            return TimeBucket.ThisWeek;
        return TimeBucket.Later;
    }

    public static string Title(TimeBucket bucket) => bucket switch
    {
        TimeBucket.Overdue => "已过期",
        TimeBucket.Today => "今天",
        TimeBucket.ThisWeek => "本周",
        _ => "以后"
    };

    public static string Key(TimeBucket bucket) => bucket switch
    {
        TimeBucket.Overdue => GroupKeys.Overdue,
        TimeBucket.Today => GroupKeys.Today,
        TimeBucket.ThisWeek => GroupKeys.ThisWeek,
        _ => GroupKeys.Later
    };
}
