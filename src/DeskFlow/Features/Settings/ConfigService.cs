using System.Text.Json;
using DeskFlow.Features.Cards.Models;

namespace DeskFlow.Features.Settings;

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

        var defaults = DeskFlowConfig.CreateDefault();
        Save(defaults);
        return defaults;
    }

    /// <summary>保存配置（原子写入）</summary>
    public void Save(DeskFlowConfig config)
    {
        try
        {
            if (!Directory.Exists(_configDir))
                Directory.CreateDirectory(_configDir);

            var json = JsonSerializer.Serialize(config, JsonOptions);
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

    public string GetConfigDirectory() => _configDir;

    public string GetCardStoragePath(string cardId)
    {
        var dir = Path.Combine(_configDir, "cards", cardId);
        if (!Directory.Exists(dir))
            Directory.CreateDirectory(dir);
        return dir;
    }

    public void Reload()
    {
        _cached = null;
        Load();
    }
}
