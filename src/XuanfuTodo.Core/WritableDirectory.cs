namespace XuanfuTodo.Core;

public static class WritableDirectory
{
    public const string ReadOnlyMessage =
        "数据目录不可写，修改不会保存。请把整个「悬浮待办」文件夹放到桌面或文档等可写位置，不要放进 Program Files。";

    public static string? Probe(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            var probe = Path.Combine(directory, ".write-probe");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ex.Message;
        }
    }
}
