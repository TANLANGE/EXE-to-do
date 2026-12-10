using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;

[assembly: AvaloniaTestApplication(typeof(XuanfuTodo.Tests.HeadlessApp))]

namespace XuanfuTodo.Tests;

public class HeadlessApp
{
    public static AppBuilder BuildAvaloniaApp()
    {
        App.EnableMainWindow = false;
        return AppBuilder.Configure<App>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
    }
}
