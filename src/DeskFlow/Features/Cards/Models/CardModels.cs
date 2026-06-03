using System.Text.Json.Serialization;

namespace DeskFlow.Features.Cards.Models;

/// <summary>卡片类型</summary>
public enum CardType
{
    /// <summary>映射收纳盒 — 不搬文件，只建链接引用</summary>
    Mapping,

    /// <summary>目标收纳盒 — 绑定真实文件夹，双向同步</summary>
    Target
}

/// <summary>拖入文件时的同步模式</summary>
public enum SyncMode
{
    /// <summary>不自动搬运（仅用于映射收纳盒）</summary>
    None,

    /// <summary>复制文件到目标目录</summary>
    Copy,

    /// <summary>移动文件到目标目录</summary>
    Move
}

/// <summary>卡片数据模型</summary>
public class CardModel
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];

    /// <summary>卡片名称</summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = "新建收纳盒";

    /// <summary>卡片类型：mapping | target</summary>
    [JsonPropertyName("cardType")]
    public string CardType { get; set; } = "mapping";

    /// <summary>目标收纳盒绑定的物理目录路径</summary>
    [JsonPropertyName("bindPath")]
    public string? BindPath { get; set; }

    /// <summary>拖入文件时的同步模式：none | copy | move</summary>
    [JsonPropertyName("syncMode")]
    public string SyncMode { get; set; } = "none";

    [JsonPropertyName("position")]
    public Position Position { get; set; } = new();

    [JsonPropertyName("size")]
    public Size Size { get; set; } = new() { Width = 320, Height = 280 };

    [JsonPropertyName("opacity")]
    public double Opacity { get; set; } = 0.78;

    /// <summary>是否启用毛玻璃效果</summary>
    [JsonPropertyName("acrylic")]
    public bool Acrylic { get; set; } = true;

    [JsonPropertyName("collapsed")]
    public bool Collapsed { get; set; }

    [JsonPropertyName("tags")]
    public List<string> Tags { get; set; } = new();

    [JsonPropertyName("items")]
    public List<CardItem> Items { get; set; } = new();

    [JsonIgnore]
    public bool IsTarget => CardType == "target";

    [JsonIgnore]
    public bool IsMapped => CardType == "mapping";

    /// <summary>是否绑定了一个有效目录</summary>
    [JsonIgnore]
    public bool IsBound => IsTarget && !string.IsNullOrWhiteSpace(BindPath) && Directory.Exists(BindPath);
}

/// <summary>卡片内的一个项目（快捷方式、文件、网址等）</summary>
public class CardItem
{
    /// <summary>项目类型</summary>
    [JsonPropertyName("type")]
    public string Type { get; set; } = "shortcut";

    /// <summary>显示名称</summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    /// <summary>目标路径（Shortcut/File/Folder 类型时使用）</summary>
    [JsonPropertyName("targetPath")]
    public string? TargetPath { get; set; }

    /// <summary>URL 地址（Url 类型时使用）</summary>
    [JsonPropertyName("url")]
    public string? Url { get; set; }

    /// <summary>命令行参数（Shortcut 类型时可选）</summary>
    [JsonPropertyName("arguments")]
    public string? Arguments { get; set; }

    /// <summary>图标路径（为空则自动提取）</summary>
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

public class Position
{
    [JsonPropertyName("x")]
    public double X { get; set; } = 100;

    [JsonPropertyName("y")]
    public double Y { get; set; } = 100;
}

public class Size
{
    [JsonPropertyName("width")]
    public double Width { get; set; } = 320;

    [JsonPropertyName("height")]
    public double Height { get; set; } = 280;
}
