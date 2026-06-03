namespace DeskFlow.Features.Common;

/// <summary>
/// 集中式日志工具。
/// 从 MainWindow 中提取，参考花笺项目的错误处理模式。
/// </summary>
public static class DebugLogger
{
    private static readonly string LogDir;
    private static readonly string LogPath;

    static DebugLogger()
    {
        LogDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DeskFlow"
        );
        LogPath = Path.Combine(LogDir, "debug.log");
    }

    /// <summary>写入日志</summary>
    public static void Log(string message)
    {
        try
        {
            if (!Directory.Exists(LogDir))
                Directory.CreateDirectory(LogDir);

            File.AppendAllText(LogPath, $"[{DateTime.Now:HH:mm:ss}] {message}\n");
        }
        catch
        {
            // 日志写入失败不抛异常
        }

        System.Diagnostics.Debug.WriteLine($"[DeskFlow] {message}");
    }

    /// <summary>写入异常日志</summary>
    public static void LogError(string context, Exception ex)
    {
        Log($"[ERROR] {context}: {ex.Message}");
        if (ex.InnerException != null)
            Log($"[ERROR] 内部异常: {ex.InnerException.Message}");
    }
}
