using System.Text;

namespace XuanfuTodo.Core;

/// <summary>
/// 先把完整内容写入同目录临时文件，再替换目标文件。
/// 读的一方要么看到旧文件，要么看到新文件，不会读到写了一半的 JSON。
/// </summary>
public static class AtomicFile
{
    static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    public static void WriteUtf8(string path, string content)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var tmp = path + ".tmp";
        try
        {
            File.WriteAllText(tmp, content, Utf8NoBom);
            if (File.Exists(path))
                File.Replace(tmp, path, destinationBackupFileName: null);
            else
                File.Move(tmp, path);
        }
        finally
        {
            if (File.Exists(tmp))
            {
                try
                {
                    File.Delete(tmp);
                }
                catch (IOException)
                {
                    // 替换已经拿走临时文件时，删除失败可以忽略。
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }
    }
}
