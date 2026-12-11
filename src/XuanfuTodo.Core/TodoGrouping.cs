namespace XuanfuTodo.Core;

public static class TodoGrouping
{
    static readonly (ScheduleGroup Group, string Key, string Title)[] Order =
    [
        (ScheduleGroup.Alert, GroupKeys.Overdue, "已过期"),
        (ScheduleGroup.Window, GroupKeys.Window, "时段"),
        (ScheduleGroup.Today, GroupKeys.Today, "今天"),
        (ScheduleGroup.Daily, GroupKeys.Daily, "每天"),
        (ScheduleGroup.ThisWeek, GroupKeys.ThisWeek, "本周"),
        (ScheduleGroup.Later, GroupKeys.Later, "以后")
    ];

    public static IReadOnlyList<TodoGroup> Build(
        IReadOnlyList<TodoItem> items,
        AppSettings settings,
        DateTimeOffset now)
    {
        var shown = items.Where(item => TodoSchedule.IsShown(item, settings, now)).ToList();
        var visible = shown.Where(item => settings.CompletedMode != CompletedDisplayMode.Hide || !item.Completed).ToList();
        List<TodoItem> parkedDone = new();
        if (settings.CompletedMode == CompletedDisplayMode.MoveToBottom)
        {
            parkedDone = visible.Where(item => item.Completed).ToList();
            visible = visible.Where(item => !item.Completed).ToList();
        }

        if (!settings.CategoriesVisible)
        {
            var flat = Flatten(visible, settings, now);
            if (parkedDone.Count > 0)
                flat.AddRange(Sorted(parkedDone, now));
            if (flat.Count == 0)
                return Array.Empty<TodoGroup>();
            return new[]
            {
                new TodoGroup
                {
                    Key = GroupKeys.All,
                    Title = "",
                    ShowHeader = false,
                    Items = flat
                }
            };
        }

        var buckets = new Dictionary<string, List<TodoItem>>(StringComparer.Ordinal);
        foreach (var item in visible)
        {
            var group = TodoSchedule.ClassifyGroup(item, settings, now);
            if (group == ScheduleGroup.Hidden)
                continue;
            var key = group == ScheduleGroup.Custom
                ? GroupKeys.Custom(item.CategoryId ?? "")
                : KeyFor(group);
            if (!buckets.TryGetValue(key, out var list))
                buckets[key] = list = new List<TodoItem>();
            list.Add(item);
        }

        var groups = new List<TodoGroup>();
        foreach (var (group, key, title) in Order)
        {
            if (buckets.TryGetValue(key, out var list) && list.Count > 0)
            {
                groups.Add(new TodoGroup
                {
                    Key = key,
                    Title = title,
                    ShowHeader = true,
                    Items = Sorted(list, now)
                });
            }
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var category in settings.CustomCategories)
        {
            if (string.IsNullOrWhiteSpace(category.Id) || !seen.Add(category.Id))
                continue;
            var key = GroupKeys.Custom(category.Id);
            if (!buckets.TryGetValue(key, out var list) || list.Count == 0)
                continue;
            groups.Add(new TodoGroup
            {
                Key = key,
                Title = string.IsNullOrWhiteSpace(category.Name) ? category.Id : category.Name,
                ShowHeader = true,
                Items = Sorted(list, now)
            });
        }

        if (parkedDone.Count > 0)
        {
            groups.Add(new TodoGroup
            {
                Key = GroupKeys.Done,
                Title = "已完成",
                ShowHeader = true,
                Items = Sorted(parkedDone, now)
            });
        }

        return groups;
    }

    static List<TodoItem> Flatten(List<TodoItem> items, AppSettings settings, DateTimeOffset now)
    {
        var buckets = new Dictionary<string, List<TodoItem>>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            var group = TodoSchedule.ClassifyGroup(item, settings, now);
            if (group == ScheduleGroup.Hidden)
                continue;
            var key = group == ScheduleGroup.Custom
                ? GroupKeys.Custom(item.CategoryId ?? "")
                : KeyFor(group);
            if (!buckets.TryGetValue(key, out var list))
                buckets[key] = list = new List<TodoItem>();
            list.Add(item);
        }

        var flat = new List<TodoItem>();
        foreach (var (_, key, _) in Order)
        {
            if (buckets.TryGetValue(key, out var list))
                flat.AddRange(Sorted(list, now));
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var category in settings.CustomCategories)
        {
            if (string.IsNullOrWhiteSpace(category.Id) || !seen.Add(category.Id))
                continue;
            if (buckets.TryGetValue(GroupKeys.Custom(category.Id), out var list))
                flat.AddRange(Sorted(list, now));
        }

        return flat;
    }

    static string KeyFor(ScheduleGroup group) => group switch
    {
        ScheduleGroup.Alert => GroupKeys.Overdue,
        ScheduleGroup.Window => GroupKeys.Window,
        ScheduleGroup.Today => GroupKeys.Today,
        ScheduleGroup.Daily => GroupKeys.Daily,
        ScheduleGroup.ThisWeek => GroupKeys.ThisWeek,
        _ => GroupKeys.Later
    };

    static List<TodoItem> Sorted(List<TodoItem> items, DateTimeOffset now) =>
        items
            .OrderBy(item => TodoSchedule.SortKey(item, now).Moment)
            .ThenBy(item => TodoSchedule.SortKey(item, now).Created)
            .ThenBy(item => item.Id, StringComparer.Ordinal)
            .ToList();
}
