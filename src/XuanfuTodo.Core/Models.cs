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

    public static string Custom(string id) => "custom:" + id;
}
