namespace XuanfuTodo.Core;

public static class TodoGrouping
{
    static readonly (string Key, string Title)[] TimeOrder =
    [
        (GroupKeys.Overdue, "已过期"),
        (GroupKeys.Today, "今天"),
        (GroupKeys.ThisWeek, "本周"),
        (GroupKeys.Later, "以后")
    ];

    public static IReadOnlyList<TodoGroup> Build(
        IReadOnlyList<TodoItem> items,
        AppSettings settings,
        DateTimeOffset now)
    {
        var visible = items.Where(item => settings.CompletedMode != CompletedDisplayMode.Hide || !item.Completed).ToList();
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
                flat.AddRange(Sorted(parkedDone));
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

        var customIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var category in settings.CustomCategories)
        {
            if (!string.IsNullOrWhiteSpace(category.Id))
                customIds.Add(category.Id);
        }

        var buckets = new Dictionary<string, List<TodoItem>>(StringComparer.Ordinal);
        foreach (var item in visible)
        {
            var key = item.CategoryId != null && customIds.Contains(item.CategoryId)
                ? GroupKeys.Custom(item.CategoryId)
                : CategoryClassifier.Key(CategoryClassifier.Classify(item.DueAt, now));
            if (!buckets.TryGetValue(key, out var list))
                buckets[key] = list = new List<TodoItem>();
            list.Add(item);
        }

        var groups = new List<TodoGroup>();
        foreach (var (key, title) in TimeOrder)
        {
            if (buckets.TryGetValue(key, out var list) && list.Count > 0)
            {
                groups.Add(new TodoGroup
                {
                    Key = key,
                    Title = title,
                    ShowHeader = true,
                    Items = Sorted(list)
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
                Items = Sorted(list)
            });
        }

        if (parkedDone.Count > 0)
        {
            groups.Add(new TodoGroup
            {
                Key = GroupKeys.Done,
                Title = "已完成",
                ShowHeader = true,
                Items = Sorted(parkedDone)
            });
        }

        return groups;
    }

    static List<TodoItem> Flatten(List<TodoItem> items, AppSettings settings, DateTimeOffset now)
    {
        var customIds = new HashSet<string>(
            settings.CustomCategories.Where(c => !string.IsNullOrWhiteSpace(c.Id)).Select(c => c.Id),
            StringComparer.Ordinal);
        var buckets = new Dictionary<string, List<TodoItem>>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            var key = item.CategoryId != null && customIds.Contains(item.CategoryId)
                ? GroupKeys.Custom(item.CategoryId)
                : CategoryClassifier.Key(CategoryClassifier.Classify(item.DueAt, now));
            if (!buckets.TryGetValue(key, out var list))
                buckets[key] = list = new List<TodoItem>();
            list.Add(item);
        }

        var flat = new List<TodoItem>();
        foreach (var (key, _) in TimeOrder)
        {
            if (buckets.TryGetValue(key, out var list))
                flat.AddRange(Sorted(list));
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var category in settings.CustomCategories)
        {
            if (string.IsNullOrWhiteSpace(category.Id) || !seen.Add(category.Id))
                continue;
            if (buckets.TryGetValue(GroupKeys.Custom(category.Id), out var list))
                flat.AddRange(Sorted(list));
        }

        return flat;
    }

    static List<TodoItem> Sorted(List<TodoItem> items)
    {
        return items
            .OrderBy(item => item.DueAt ?? DateTimeOffset.MaxValue)
            .ThenBy(item => item.CreatedAt)
            .ThenBy(item => item.Id, StringComparer.Ordinal)
            .ToList();
    }
}
