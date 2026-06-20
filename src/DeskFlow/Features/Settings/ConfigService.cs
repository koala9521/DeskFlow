using System.Text.Json;
using DeskFlow.Features.Cards.Models;

namespace DeskFlow.Features.Settings;

/// <summary>配置服务 — JSON 读写</summary>
public class ConfigService
{
    private const string LegacyAccentColor = "#8B5CF6";
    private const string CurrentAccentColor = "#2563EB";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip
    };

    private readonly string _configDir;
    private readonly string _configPath;
    private DeskFlowConfig? _cached;

    public ConfigService(string? configDirectory = null)
    {
        _configDir = configDirectory ?? Path.Combine(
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
                    var migrated = MigrateLoadedConfig(config);
                    _cached = config;
                    if (migrated)
                        Save(config);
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

    public static bool MigrateLoadedConfig(DeskFlowConfig config)
    {
        var changed = false;

        if (config.Version < DeskFlowConfig.CurrentVersion)
        {
            // v3: 统一把历史默认强调色迁到新的单色默认值。
            if (config.Version < 3 &&
                string.Equals(config.Settings.AccentColor, LegacyAccentColor, StringComparison.OrdinalIgnoreCase))
            {
                config.Settings.AccentColor = CurrentAccentColor;
                changed = true;
            }

            config.Version = DeskFlowConfig.CurrentVersion;
            changed = true;
        }

        changed |= NormalizeHotkeyProperty(
            config.Settings.OpenPanelHotkey,
            normalized => config.Settings.OpenPanelHotkey = normalized);
        changed |= NormalizeHotkeyProperty(
            config.Settings.ToggleCardsHotkey,
            normalized => config.Settings.ToggleCardsHotkey = normalized);

        foreach (var item in config.DockBar.Items)
        {
            changed |= NormalizeHotkeyProperty(
                item.Hotkey,
                normalized => item.Hotkey = normalized);
        }

        return changed;
    }

    private static bool NormalizeHotkeyProperty(string? hotkey, Action<string?> apply)
    {
        if (string.IsNullOrWhiteSpace(hotkey))
        {
            if (hotkey == null)
                return false;

            apply(null);
            return true;
        }

        if (Features.Common.HotkeyService.TryNormalizeHotkey(hotkey, out var normalized, out _))
        {
            if (string.Equals(hotkey, normalized, StringComparison.Ordinal))
                return false;

            apply(normalized);
            return true;
        }

        apply(null);
        return true;
    }
}
