using System.Runtime.InteropServices;
using XuanfuTodo.Core;

namespace XuanfuTodo;

static class AppServices
{
    public static TodoStore Todos { get; set; } = null!;
    public static SettingsStore Settings { get; set; } = null!;
    public static string? WriteError { get; set; }
    public static SingleInstance? Instance { get; set; }
}

static class NativeMessage
{
    public static void Info(string text, string caption)
    {
        if (OperatingSystem.IsWindows())
        {
            MessageBox(IntPtr.Zero, text, caption, 0x00000040);
            return;
        }

        Console.Error.WriteLine(caption + ": " + text);
    }

    public static void Open(string? url)
    {
        var safe = UpdateChecker.SanitizeUrl(url);
        if (safe == null)
            return;
        ProcessLaunch(safe);
    }

    public static void ProcessLaunch(string url)
    {
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url)
        {
            UseShellExecute = true
        });
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "MessageBoxW")]
    static extern int MessageBox(IntPtr hWnd, string text, string caption, uint type);
}

sealed class SingleInstance : IDisposable
{
    FileStream? _lock;

    public bool TryAcquire(string path)
    {
        try
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            _lock = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public void Dispose()
    {
        _lock?.Dispose();
        _lock = null;
    }
}
