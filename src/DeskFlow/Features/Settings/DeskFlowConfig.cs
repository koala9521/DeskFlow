using System.Text.Json.Serialization;
using DeskFlow.Features.Cards.Models;

namespace DeskFlow.Features.Settings;

/// <summary>根配置</summary>
public class DeskFlowConfig
{
    public const int CurrentVersion = 3;

    [JsonPropertyName("version")]
    public int Version { get; set; } = CurrentVersion;

    [JsonPropertyName("workspaces")]
    public List<Workspace> Workspaces { get; set; } = new();

    [JsonPropertyName("cards")]
    public List<CardModel> Cards { get; set; } = new();

    [JsonPropertyName("dockBar")]
    public DockBarConfig DockBar { get; set; } = new();

    [JsonPropertyName("settings")]
    public AppSettings Settings { get; set; } = new();

    /// <summary>创建默认配置（含示例卡片）</summary>
    public static DeskFlowConfig CreateDefault()
    {
        var devCard = new CardModel
        {
            Id = "card_dev",
            Name = "🛠 常用工具",
            CardType = "mapping",
            Position = new Position { X = 80, Y = 120 },
            Items = new List<CardItem>
            {
                new() { Type = "shortcut", Name = "计算器", TargetPath = Path.Combine(Environment.SystemDirectory, "calc.exe") },
                new() { Type = "shortcut", Name = "记事本", TargetPath = Path.Combine(Environment.SystemDirectory, "notepad.exe") },
                new() { Type = "separator", Name = "---" },
                new() { Type = "folder", Name = "文档", TargetPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) },
                new() { Type = "folder", Name = "桌面", TargetPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop) },
            }
        };

        var docCard = new CardModel
        {
            Id = "card_doc",
            Name = "📄 项目文件",
            CardType = "target",
            BindPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            SyncMode = "copy",
            Position = new Position { X = 450, Y = 120 },
            Acrylic = true
        };

        return new DeskFlowConfig
        {
            Workspaces = new List<Workspace>
            {
                new() { Id = "ws_main", Name = "主工作区", Cards = new() { "card_dev", "card_doc" } }
            },
            Cards = new List<CardModel> { devCard, docCard },
            DockBar = new DockBarConfig
            {
                Position = "left",
                Width = 64,
                AutoHide = true,
                Items = new List<DockItem>
                {
                    new() { Name = "文件资源管理器", TargetPath = "explorer.exe", Hotkey = null },
                    new() { Name = "终端", TargetPath = "wt.exe", Hotkey = null },
                }
            }
        };
    }
}

/// <summary>工作区</summary>
public class Workspace
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];

    [JsonPropertyName("name")]
    public string Name { get; set; } = "新工作区";

    /// <summary>包含的卡片 ID 列表</summary>
    [JsonPropertyName("cards")]
    public List<string> Cards { get; set; } = new();
}

/// <summary>侧边栏配置</summary>
public class DockBarConfig
{
    [JsonPropertyName("position")]
    public string Position { get; set; } = "left";

    [JsonPropertyName("width")]
    public double Width { get; set; } = 64;

    [JsonPropertyName("autoHide")]
    public bool AutoHide { get; set; } = true;

    [JsonPropertyName("items")]
    public List<DockItem> Items { get; set; } = new();
}

/// <summary>侧边栏项目</summary>
public class DockItem
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("targetPath")]
    public string TargetPath { get; set; } = "";

    [JsonPropertyName("hotkey")]
    public string? Hotkey { get; set; }
}

/// <summary>应用主题</summary>
public enum AppTheme
{
    /// <summary>纯黑背景</summary>
    Black,
    /// <summary>纯白背景</summary>
    White,
    /// <summary>透明背景</summary>
    Transparent,
    /// <summary>亚克力效果（Windows Acrylic）</summary>
    Acrylic,
    /// <summary>Mica 效果（Windows 11）</summary>
    Mica,
    /// <summary>液态玻璃（默认，带边框和阴影的自定义风格）</summary>
    LiquidGlass,
}

/// <summary>应用设置</summary>
public class AppSettings
{
    [JsonPropertyName("theme")]
    public string Theme { get; set; } = "liquid-glass";

    [JsonPropertyName("accentColor")]
    public string AccentColor { get; set; } = "#2563EB";

    [JsonPropertyName("acrylicOpacity")]
    public double AcrylicOpacity { get; set; } = 0.25;

    [JsonPropertyName("openPanelHotkey")]
    public string? OpenPanelHotkey { get; set; }

    [JsonPropertyName("toggleCardsHotkey")]
    public string? ToggleCardsHotkey { get; set; }

    /// <summary>解析主题枚举</summary>
    [JsonIgnore]
    public AppTheme ThemeEnum => Theme switch
    {
        "black" => AppTheme.Black,
        "white" => AppTheme.White,
        "transparent" => AppTheme.Transparent,
        "acrylic" => AppTheme.Acrylic,
        "mica" => AppTheme.Mica,
        _ => AppTheme.LiquidGlass,
    };
}
