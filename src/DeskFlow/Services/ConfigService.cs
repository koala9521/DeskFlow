using System.Text.Json;
using DeskFlow.Models;

namespace DeskFlow.Services;

/// <summary>配置服务 — JSON 读写</summary>
public class ConfigService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip
    };

    private readonly string _configDir;
    private readonly string _configPath;
    private DeskFlowConfig? _cached;

    public ConfigService()
    {
        // 配置文件放在用户文档目录下的 .deskflow 文件夹
        _configDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DeskFlow"
        );
        _configPath = Path.Combine(_configDir, "config.json");
    }

    /// <summary>加载配置，不存在则创建默认配置</summary>
    public DeskFlowConfig Load()
    {
        if (_cached != null) return _cached;

        if (File.Exists(_configPath))
        {
            try
            {
                var json = File.ReadAllText(_configPath);
                var config = JsonSerializer.Deserialize<DeskFlowConfig>(json, JsonOptions);
                // 只有当配置有效且包含数据时才使用，否则重新生成默认
                if (config != null && (config.Cards.Count > 0 || config.Workspaces.Count > 0))
                {
                    _cached = config;
                    return config;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ConfigService] 配置加载失败: {ex.Message}");
            }
        }

        // 首次使用或无有效数据，创建默认配置并保存
        var defaults = DeskFlowConfig.CreateDefault();
        Save(defaults);
        return defaults;
    }

    /// <summary>保存配置</summary>
    public void Save(DeskFlowConfig config)
    {
        try
        {
            if (!Directory.Exists(_configDir))
                Directory.CreateDirectory(_configDir);

            var json = JsonSerializer.Serialize(config, JsonOptions);
            // 原子写入：先写临时文件再替换
            var tmpPath = _configPath + ".tmp";
            File.WriteAllText(tmpPath, json);
            if (File.Exists(_configPath))
                File.Replace(tmpPath, _configPath, null);
            else
                File.Move(tmpPath, _configPath);

            _cached = config;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[ConfigService] 配置保存失败: {ex.Message}");
        }
    }

    /// <summary>获取配置目录路径</summary>
    public string GetConfigDirectory() => _configDir;

    /// <summary>获取某个卡片绑定的目录路径，若无则创建</summary>
    public string GetCardStoragePath(string cardId)
    {
        var dir = Path.Combine(_configDir, "cards", cardId);
        if (!Directory.Exists(dir))
            Directory.CreateDirectory(dir);
        return dir;
    }

    /// <summary>刷新缓存（重新从磁盘加载）</summary>
    public void Reload()
    {
        _cached = null;
        Load();
    }
}
