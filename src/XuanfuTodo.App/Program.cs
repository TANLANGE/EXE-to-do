using Avalonia;
using XuanfuTodo.Core;

namespace XuanfuTodo;

static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        var dataDir = DataPaths.DataDirectory;
        var writeError = WritableDirectory.Probe(dataDir);
        var readOnly = writeError != null;
        AppServices.WriteError = writeError;
        AppServices.Todos = new TodoStore(DataPaths.TodosPath, readOnly);
        AppServices.Settings = new SettingsStore(DataPaths.SettingsPath, readOnly);

        if (!readOnly)
        {
            AppServices.Instance = new SingleInstance();
            if (!AppServices.Instance.TryAcquire(DataPaths.InstanceLockPath))
            {
                AppServices.Todos.Dispose();
                AppServices.Settings.Dispose();
                NativeMessage.Info("悬浮待办已经在运行，请看任务栏右下角的托盘图标。", "悬浮待办");
                return;
            }
        }
        else
        {
            NativeMessage.Info(WritableDirectory.ReadOnlyMessage + "\n\n" + dataDir
                               + (string.IsNullOrWhiteSpace(writeError) ? "" : "\n\n" + writeError),
                "悬浮待办");
        }

        try
        {
            StartupRegistration.Apply(AppServices.Settings.Document.LaunchAtStartup);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("开机自启没有同步：" + ex.Message);
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

        AppServices.Todos.Dispose();
        AppServices.Settings.Dispose();
        AppServices.Instance?.Dispose();
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
