using System.Collections.Concurrent;
using System.IO;
using DeskFlow.Features.Cards.Models;
using DeskFlow.Features.Settings;

namespace DeskFlow.Services;

/// <summary>文件同步服务 — 为目标收纳盒提供双向文件同步</summary>
public class FileSyncService : IDisposable
{
    private readonly ConcurrentDictionary<string, FileSystemWatcher> _watchers = new();
    private readonly ConcurrentDictionary<string, CardModel> _cards = new();
    private readonly ConfigService _configService;

    // 防抖：防止文件事件重复触发
    private readonly HashSet<string> _pendingEvents = new();
    private readonly Timer? _debounceTimer;
    private volatile bool _disposed; // Dispose 标记，阻止释放后的回调执行

    public event Action<string>? CardContentChanged;

    public FileSyncService(ConfigService configService)
    {
        _configService = configService;
        _debounceTimer = new Timer(FlushPendingEvents, null, 1000, 500);
    }

    /// <summary>注册一个目标收纳盒的同步监听</summary>
    public void RegisterCard(CardModel card)
    {
        if (card.CardType != "target" || string.IsNullOrWhiteSpace(card.BindPath))
            return;

        var path = card.BindPath;
        if (!Directory.Exists(path))
        {
            System.Diagnostics.Debug.WriteLine($"[FileSync] 目录不存在: {path}");
            return;
        }

        // 如果已经注册，先取消
        UnregisterCard(card.Id);

        _cards[card.Id] = card;

        var watcher = new FileSystemWatcher(path)
        {
            IncludeSubdirectories = false,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.Size
        };

        watcher.Created += (s, e) => OnFileEvent(card.Id, e.Name ?? "");
        watcher.Deleted += (s, e) => OnFileEvent(card.Id, e.Name ?? "");
        watcher.Renamed += (s, e) => OnFileEvent(card.Id, e.Name ?? "");
        watcher.Changed += (s, e) => OnFileEvent(card.Id, e.Name ?? "");
        watcher.Error += (s, e) =>
        {
            System.Diagnostics.Debug.WriteLine($"[FileSync] Watcher Error [{card.Id}]: {e.GetException().Message}");
        };

        watcher.EnableRaisingEvents = true;
        _watchers[card.Id] = watcher;

        System.Diagnostics.Debug.WriteLine($"[FileSync] 已监听: {path} [{card.Id}]");
    }

    /// <summary>取消注册</summary>
    public void UnregisterCard(string cardId)
    {
        if (_watchers.TryRemove(cardId, out var watcher))
        {
            watcher.EnableRaisingEvents = false;
            watcher.Dispose();
        }
        _cards.TryRemove(cardId, out _);
    }

    private void OnFileEvent(string cardId, string fileName)
    {
        if (_disposed) return; // 释放后不再收集事件
        lock (_pendingEvents)
        {
            _pendingEvents.Add(cardId);
        }
    }

    /// <summary>防抖处理：收集一段时间内的事件后统一通知</summary>
    private void FlushPendingEvents(object? state)
    {
        if (_disposed) return; // 释放后的回调直接忽略

        HashSet<string> toNotify;
        lock (_pendingEvents)
        {
            toNotify = new HashSet<string>(_pendingEvents);
            _pendingEvents.Clear();
        }

        foreach (var cardId in toNotify)
        {
            CardContentChanged?.Invoke(cardId);
        }
    }

    /// <summary>将文件复制或移动到目标收纳盒的绑定目录</summary>
    public Task<string?> AddFileToTargetCard(string cardId, string sourcePath, SyncMode mode) =>
        AddPathToTargetCard(cardId, sourcePath, mode);

    public async Task<string?> AddPathToTargetCard(string cardId, string sourcePath, SyncMode mode)
    {
        if (!_cards.TryGetValue(cardId, out var card))
            return null;

        if (string.IsNullOrWhiteSpace(card.BindPath) || !Directory.Exists(card.BindPath))
            return null;

        var itemName = Path.GetFileName(sourcePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        var destPath = Path.Combine(card.BindPath, itemName);

        try
        {
            await Task.Run(() =>
            {
                if (File.Exists(sourcePath))
                {
                    if (mode == SyncMode.Copy)
                        File.Copy(sourcePath, destPath, overwrite: true);
                    else if (mode == SyncMode.Move)
                        File.Move(sourcePath, destPath, overwrite: true);
                }
                else if (Directory.Exists(sourcePath))
                {
                    if (mode == SyncMode.Copy)
                        CopyDirectory(sourcePath, destPath, overwrite: true);
                    else if (mode == SyncMode.Move)
                    {
                        if (Directory.Exists(destPath))
                            Directory.Delete(destPath, recursive: true);
                        Directory.Move(sourcePath, destPath);
                    }
                }
            });

            return File.Exists(destPath) || Directory.Exists(destPath) ? destPath : null;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[FileSync] 添加文件失败: {ex.Message}");
            return null;
        }
    }

    /// <summary>从目标收纳盒删除文件（移到回收站）</summary>
    public void DeleteFile(string filePath)
    {
        try
        {
            if (File.Exists(filePath))
            {
                // 使用 Microsoft.VisualBasic 的文件操作移到回收站
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(
                    filePath,
                    Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin
                );
            }
            else if (Directory.Exists(filePath))
            {
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(
                    filePath,
                    Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                    Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin
                );
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[FileSync] 删除文件失败: {ex.Message}");
        }
    }

    /// <summary>扫描目标目录，获取当前文件列表</summary>
    public List<string> ScanDirectory(string dirPath)
    {
        try
        {
            if (!Directory.Exists(dirPath))
                return new();

            return Directory.GetFiles(dirPath)
                .Concat(Directory.GetDirectories(dirPath))
                .OrderBy(f => f)
                .ToList();
        }
        catch
        {
            return new();
        }
    }

    public void Dispose()
    {
        _disposed = true; // ① 先设标记，阻止新回调和已排队回调继续执行

        // ② 停止定时器（不再产生新回调）
        _debounceTimer?.Change(Timeout.Infinite, Timeout.Infinite);

        // ③ 停用并释放所有文件监听器
        foreach (var watcher in _watchers.Values)
        {
            watcher.EnableRaisingEvents = false;
            watcher.Dispose();
        }
        _watchers.Clear();
        _cards.Clear();

        // ④ 最后释放定时器（此时已无新回调排队）
        _debounceTimer?.Dispose();
    }

    private static void CopyDirectory(string sourceDir, string destDir, bool overwrite)
    {
        Directory.CreateDirectory(destDir);

        foreach (var file in Directory.GetFiles(sourceDir))
        {
            var destFile = Path.Combine(destDir, Path.GetFileName(file));
            File.Copy(file, destFile, overwrite);
        }

        foreach (var directory in Directory.GetDirectories(sourceDir))
        {
            var destSubDir = Path.Combine(destDir, Path.GetFileName(directory));
            CopyDirectory(directory, destSubDir, overwrite);
        }
    }
}
