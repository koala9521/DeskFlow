using System.Text.Json.Serialization;

namespace DeskFlow.Models;

/// <summary>卡片内的一个项目（快捷方式、文件、网址等）</summary>
public class CardItem
{
    /// <summary>项目类型</summary>
    [JsonPropertyName("type")]
    public string Type { get; set; } = "shortcut";

    /// <summary>显示名称</summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    /// <summary>
    /// 目标路径（Shortcut/File/Folder 类型时使用）
    /// </summary>
    [JsonPropertyName("targetPath")]
    public string? TargetPath { get; set; }

    /// <summary>URL 地址（Url 类型时使用）</summary>
    [JsonPropertyName("url")]
    public string? Url { get; set; }

    /// <summary>命令行参数（Shortcut 类型时可选）</summary>
    [JsonPropertyName("arguments")]
    public string? Arguments { get; set; }

    /// <summary>
    /// 图标路径（为空则自动提取）
    /// </summary>
    [JsonPropertyName("iconPath")]
    public string? IconPath { get; set; }

    [JsonIgnore]
    public bool IsSeparator => Type == "separator";

    /// <summary>从真实文件路径创建快捷方式项</summary>
    public static CardItem FromPath(string filePath)
    {
        var attr = File.GetAttributes(filePath);
        var isDir = attr.HasFlag(FileAttributes.Directory);

        return new CardItem
        {
            Type = isDir ? "folder" : "shortcut",
            Name = Path.GetFileNameWithoutExtension(filePath),
            TargetPath = filePath
        };
    }

    /// <summary>创建 URL 项</summary>
    public static CardItem FromUrl(string name, string url)
    {
        return new CardItem
        {
            Type = "url",
            Name = name,
            Url = url
        };
    }
}
