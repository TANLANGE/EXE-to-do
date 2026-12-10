using Microsoft.Win32;

namespace XuanfuTodo;

static class StartupRegistration
{
    const string ValueName = "XuanfuTodo";
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static string? ExePath => Environment.ProcessPath;

    public static bool CanRegister =>
        OperatingSystem.IsWindows()
        && ExePath is { } path
        && path.EndsWith("XuanfuTodo.exe", StringComparison.OrdinalIgnoreCase);

    public static void Apply(bool enabled)
    {
        if (!CanRegister || ExePath == null || !OperatingSystem.IsWindows())
            return;

        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true)
                        ?? throw new InvalidOperationException("无法打开当前用户的启动项。");
        if (enabled)
            key.SetValue(ValueName, "\"" + ExePath + "\"");
        else
            key.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}
