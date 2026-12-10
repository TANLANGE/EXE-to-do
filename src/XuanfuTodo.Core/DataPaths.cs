namespace XuanfuTodo.Core;

/// <summary>
/// 数据跟程序放在一起，不使用 %APPDATA%。
/// 单文件发布时 BaseDirectory 仍是 exe 所在目录。
/// </summary>
public static class DataPaths
{
    public static string AppDirectory => AppContext.BaseDirectory;

    public static string DataDirectory => Path.Combine(AppContext.BaseDirectory, "data");

    public static string TodosPath => Path.Combine(DataDirectory, "todos.json");

    public static string SettingsPath => Path.Combine(DataDirectory, "settings.json");

    public static string InstanceLockPath => Path.Combine(DataDirectory, ".instance.lock");
}
