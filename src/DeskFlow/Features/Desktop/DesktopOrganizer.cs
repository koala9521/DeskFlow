using DeskFlow.Features.Common;

namespace DeskFlow.Features.Desktop;

/// <summary>
/// 桌面整理工具 — 将桌面文件按类别归档。
/// 从 MainWindow 中提取，职责单一化。
/// </summary>
public static class DesktopOrganizer
{
    private static readonly Dictionary<string, string> CategoryMap = new()
    {
        { ".doc", "文档" }, { ".docx", "文档" }, { ".pdf", "文档" },
        { ".txt", "文档" }, { ".md", "文档" }, { ".xlsx", "文档" },
        { ".jpg", "图片" }, { ".png", "图片" }, { ".gif", "图片" },
        { ".bmp", "图片" }, { ".svg", "图片" }, { ".webp", "图片" },
        { ".zip", "压缩包" }, { ".rar", "压缩包" }, { ".7z", "压缩包" },
        { ".exe", "安装包" }, { ".msi", "安装包" },
    };

    /// <summary>整理结果</summary>
    public record OrganizeResult(int MovedCount, string ArchivePath);

    /// <summary>
    /// 将桌面文件按类别归档到文档目录。
    /// </summary>
    public static OrganizeResult OrganizeDesktop()
    {
        var desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
        var archiveDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "DeskFlow_Archive"
        );

        if (!Directory.Exists(archiveDir))
            Directory.CreateDirectory(archiveDir);

        var movedCount = 0;

        foreach (var file in Directory.GetFiles(desktopPath))
        {
            var ext = Path.GetExtension(file).ToLowerInvariant();

            // 不移动快捷方式
            if (ext is ".lnk" or ".url")
                continue;

            var category = GetCategory(ext);
            var targetDir = Path.Combine(archiveDir, category);

            if (!Directory.Exists(targetDir))
                Directory.CreateDirectory(targetDir);

            try
            {
                var dest = Path.Combine(targetDir, Path.GetFileName(file));
                if (!File.Exists(dest))
                {
                    File.Move(file, dest);
                    movedCount++;
                }
            }
            catch (Exception ex)
            {
                DebugLogger.LogError($"桌面整理: 跳过文件 {file}", ex);
            }
        }

        DebugLogger.Log($"桌面整理完成: 归档 {movedCount} 个文件");
        return new OrganizeResult(movedCount, archiveDir);
    }

    private static string GetCategory(string extension) =>
        CategoryMap.TryGetValue(extension, out var category) ? category : "其他";
}
