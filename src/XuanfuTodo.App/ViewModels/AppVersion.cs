using System.Reflection;

namespace XuanfuTodo.ViewModels;

public static class AppVersion
{
    public static string Current
    {
        get
        {
            var info = typeof(AppVersion).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (string.IsNullOrWhiteSpace(info))
                return "0.1.3";
            var plus = info.IndexOf('+');
            if (plus >= 0)
                info = info[..plus];
            return info.Trim();
        }
    }
}
