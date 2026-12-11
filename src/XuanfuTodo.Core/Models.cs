using System.Text.Json;
using System.Text.Json.Serialization;

namespace XuanfuTodo.Core;

public enum CompletedDisplayMode
{
    GrayStrike = 0,
    MoveToBottom = 1,
    Hide = 2
}

public enum TimeBucket
{
    Overdue,
    Today,
    ThisWeek,
    Later
}

public sealed class TodoItem
{
    public string Id { get; set; } = "";
    public string Content { get; set; } = "";
    public bool Completed { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? DueAt { get; set; }
    public string? CategoryId { get; set; }

    /// <summary>dated、daily、window。省略时按 dated。</summary>
    public string? Kind { get; set; }

    /// <summary>
    /// 时间段开始。可写 HH:mm（每天重复）、yyyy-MM-dd HH:mm / yyyy-MM-ddTHH:mm（带日期时刻）、
    /// 或 yyyy-MM-dd（只写日期，按当天 0 点）。
    /// </summary>
    public string? WindowStart { get; set; }

    /// <summary>
    /// 时间段结束。格式同 windowStart。只写日期时表示那天结束（次日 0 点之前）。
    /// 两端都是 HH:mm 时必须在同一天且结束晚于开始；带日期时结束必须晚于开始。
    /// </summary>
    public string? WindowEnd { get; set; }

    /// <summary>每天或「只写几点」的时间段在哪一天被标成完成，yyyy-MM-dd，按本机日期。</summary>
    public string? CompletedOn { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

public sealed class TodoDocument
{
    public int Version { get; set; } = 1;
    public int Revision { get; set; }
    public List<TodoItem> Items { get; set; } = new();

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

public sealed class CustomCategory
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

public sealed class AppSettings
{
    public int Version { get; set; } = 1;
    public int Revision { get; set; }
    public bool NeonEnabled { get; set; } = true;
    public bool CategoriesVisible { get; set; } = true;
    public CompletedDisplayMode CompletedMode { get; set; } = CompletedDisplayMode.GrayStrike;
    public bool LaunchAtStartup { get; set; }
    /// <summary>时间段开始之前是否不显示。默认 true。关闭后，开始前也显示，用普通细色带，不算超时。</summary>
    public bool HideWindowBeforeStart { get; set; } = true;
    public double? Left { get; set; }
    public double? Top { get; set; }
    public double Width { get; set; } = 360;
    public double Height { get; set; } = 640;
    public List<CustomCategory> CustomCategories { get; set; } = new();

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

public sealed class TodoGroup
{
    public required string Key { get; init; }
    public required string Title { get; init; }
    public bool ShowHeader { get; init; }
    public required IReadOnlyList<TodoItem> Items { get; init; }
}

public static class GroupKeys
{
    public const string Overdue = "overdue";
    public const string Today = "today";
    public const string ThisWeek = "thisWeek";
    public const string Later = "later";
    public const string Done = "done";
    public const string All = "all";
    public const string Window = "window";
    public const string Daily = "daily";

    public static string Custom(string id) => "custom:" + id;
}
