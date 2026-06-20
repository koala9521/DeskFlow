using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using DeskFlow.Features.Cards.Models;
using DeskFlow.Features.Common;
using DeskFlow.Features.Settings;
using DeskFlow.Services;
using Microsoft.Win32;

namespace DeskFlow.Controls;

/// <summary>
/// 浮动卡片 — 三种收纳盒（映射/目标/临时）的 UI 容器。
/// 支持自定义尺寸预设、真实图标、拖拽、缩放。
/// </summary>
public partial class FloatingCard : Window, INotifyPropertyChanged
{
    private readonly CardModel _model;
    private readonly FileSyncService _syncService;
    private readonly ConfigService _configService;
    private bool _isCollapsed;
    private bool _isResizing;
    private Point _resizeStart;
    private System.Windows.Size _resizeOriginalSize;
    private IntPtr _windowHandle;

    public event Action<FloatingCard>? CardClosed;
    public event Action<FloatingCard>? CardChanged;
    public event Action<FloatingCard>? CardDeleteRequested;

    #region 绑定属性

    public string CardName
    {
        get => _model.Name;
        set { _model.Name = value; OnPropertyChanged(); }
    }

    public string DisplayIcon => _model.IsTarget ? "📂" : _model.IsTemp ? "📋" : "📦";

    public string TypeLabelText => _model.IsTarget ? "目标收纳盒" : _model.IsTemp ? "临时文件卡" : "映射收纳盒";

    public string CollapseIcon => _isCollapsed ? "□" : "─";

    public Brush AccentBrush => BuildAccentBrush(alpha: 0xFF);

    public Brush AccentSoftBrush => BuildAccentBrush(alpha: _model.AppearanceStyle == "solid" ? (byte)0x88 : (byte)0x33);

    public Brush CardBackgroundBrush => BuildCardBackgroundBrush();

    public Brush CardBorderBrush => BuildCardBorderBrush();

    public Thickness CardBorderThickness => _model.AppearanceStyle switch
    {
        "outline" => new Thickness(2),
        "solid" => new Thickness(1.5),
        _ => new Thickness(1),
    };

    public bool IsCollapsed
    {
        get => _isCollapsed;
        set { _isCollapsed = value; OnPropertyChanged(); OnPropertyChanged(nameof(CollapseIcon)); UpdateCollapseState(); }
    }

    public DropShadowEffect CardShadow { get; } = new()
    {
        Color = Colors.Black,
        Opacity = 0.35,
        BlurRadius = 24,
        ShadowDepth = 6,
        Direction = 270
    };

    public string SizeLabel => _model.SizePreset switch
    {
        "small" => "小",
        "large" => "大",
        _ => "中"
    };

    #endregion

    public CardModel Model => _model;

    public FloatingCard(CardModel model, ConfigService configService, FileSyncService syncService)
    {
        _model = model;
        _configService = configService;
        _syncService = syncService;

        InitializeComponent();
        DataContext = this;

        // 从模型恢复状态
        Left = model.Position.X;
        Top = model.Position.Y;
        Width = model.Size.Width;
        Height = model.Size.Height;
        Opacity = model.Opacity;

        CardName = model.Name;
        TypeLabel.Text = TypeLabelText;
        ApplyAppearance();

        // 目标收纳盒显示绑定路径
        if (model.IsTarget && !string.IsNullOrWhiteSpace(model.BindPath))
        {
            BindPathBar.Visibility = Visibility.Visible;
            BindPathText.Text = model.BindPath;
        }

        // 临时文件卡显示存储路径
        if (model.IsTemp)
        {
            var tempDir = GetTempStoragePath();
            BindPathBar.Visibility = Visibility.Visible;
            BindPathText.Text = $"📋 {tempDir}";
        }

        // 加载内容项
        ReloadItems();

        Loaded += OnLoaded;
        LostFocus += OnLostFocus;
        LocationChanged += (s, e) => SavePosition();
    }

    /// <summary>获取临时文件卡的存储目录</summary>
    private string GetTempStoragePath()
    {
        // 自定义路径优先，不存在则重建
        if (!string.IsNullOrWhiteSpace(_model.TempPath))
        {
            if (!Directory.Exists(_model.TempPath))
                Directory.CreateDirectory(_model.TempPath);
            return _model.TempPath;
        }

        var defaultPath = Path.Combine(Path.GetTempPath(), "DeskFlow", _model.Id);
        _model.TempPath = defaultPath;
        if (!Directory.Exists(defaultPath))
            Directory.CreateDirectory(defaultPath);
        return defaultPath;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _windowHandle = new WindowInteropHelper(this).Handle;

        var config = _configService.Load();
        ThemeManager.ApplyTheme(this, config.Settings.ThemeEnum);

        WindowInterop.SetRoundCorners(_windowHandle, small: false);
        WindowInterop.SetTopmost(_windowHandle, true);

        // 目标收纳盒注册文件监听
        if (_model.IsTarget && _model.IsBound)
        {
            _syncService.CardContentChanged += OnSyncContentChanged;
            _syncService.RegisterCard(_model);
        }
    }

    private void OnLostFocus(object? sender, EventArgs e) { }

    #region 拖拽

    private void OnTitleBarMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            Opacity = 0.7; // 拖拽时半透明预览
            // DragMove() 是 WPF 内置拖拽，自动处理鼠标捕获和位置追踪
            DragMove();
            Opacity = _model.Opacity; // 拖拽结束恢复透明度
        }
    }

    /// <summary>更改卡片类型（保留项目内容和位置）</summary>
    private void ChangeCardType(string newType)
    {
        var oldType = _model.CardType;
        if (oldType == newType) return;

        _model.CardType = newType;
        _model.SyncMode = newType switch { "target" => "copy", "temp" => "none", _ => "none" };

        // 更新 UI
        TypeLabel.Text = TypeLabelText;
        OnPropertyChanged(nameof(DisplayIcon));

        // 更新绑定路径显示
        BindPathBar.Visibility = newType switch
        {
            "target" when !string.IsNullOrWhiteSpace(_model.BindPath) => Visibility.Visible,
            "temp" => Visibility.Visible,
            _ => Visibility.Collapsed
        };
        BindPathText.Text = newType switch
        {
            "target" => _model.BindPath ?? "",
            "temp" => GetTempStoragePath(),
            _ => ""
        };

        NotifyChanged();
    }

    private void ApplyAppearance()
    {
        OnPropertyChanged(nameof(AccentBrush));
        OnPropertyChanged(nameof(AccentSoftBrush));
        OnPropertyChanged(nameof(CardBackgroundBrush));
        OnPropertyChanged(nameof(CardBorderBrush));
        OnPropertyChanged(nameof(CardBorderThickness));
    }

    private SolidColorBrush BuildAccentBrush(byte alpha)
    {
        var color = ParseAccentColor(_model.AccentColor);
        var brush = new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B));
        brush.Freeze();
        return brush;
    }

    private SolidColorBrush BuildCardBackgroundBrush()
    {
        var accent = ParseAccentColor(_model.AccentColor);
        Color backgroundColor = _model.AppearanceStyle switch
        {
            "solid" => Color.FromArgb(0x8C, accent.R, accent.G, accent.B),
            "outline" => Color.FromArgb(0xCC, 0x14, 0x18, 0x22),
            _ => Color.FromArgb(0xB8, 0x1E, 0x1E, 0x2D),
        };

        var brush = new SolidColorBrush(backgroundColor);
        brush.Freeze();
        return brush;
    }

    private SolidColorBrush BuildCardBorderBrush()
    {
        var accent = ParseAccentColor(_model.AccentColor);
        Color borderColor = _model.AppearanceStyle switch
        {
            "solid" => Color.FromArgb(0xCC, 0xFF, 0xFF, 0xFF),
            "outline" => Color.FromArgb(0xFF, accent.R, accent.G, accent.B),
            _ => Color.FromArgb(0x99, accent.R, accent.G, accent.B),
        };

        var brush = new SolidColorBrush(borderColor);
        brush.Freeze();
        return brush;
    }

    private static Color ParseAccentColor(string? colorHex)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(colorHex))
                return (Color)ColorConverter.ConvertFromString(colorHex);
        }
        catch
        {
        }

        return (Color)ColorConverter.ConvertFromString("#2563EB");
    }

    #endregion

    #region 缩放

    private void OnResizeStart(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) return;

        _isResizing = true;
        _resizeStart = e.GetPosition(this);
        _resizeOriginalSize = new System.Windows.Size(Width, Height);
        _model.SizePreset = "free";
        OnPropertyChanged(nameof(SizeLabel));
        CaptureMouse();
        MouseMove += OnResizeMouseMove;
        MouseUp += OnResizeMouseUp;
    }

    private void OnResizeMouseMove(object sender, MouseEventArgs e)
    {
        if (!_isResizing) return;

        var pos = e.GetPosition(this);
        var newWidth = Math.Max(200, _resizeOriginalSize.Width + pos.X - _resizeStart.X);
        var newHeight = Math.Max(120, _resizeOriginalSize.Height + pos.Y - _resizeStart.Y);

        Width = newWidth;
        Height = newHeight;
        _model.Size.Width = newWidth;
        _model.Size.Height = newHeight;
    }

    private void OnResizeMouseUp(object sender, MouseButtonEventArgs e)
    {
        _isResizing = false;
        ReleaseMouseCapture();
        MouseMove -= OnResizeMouseMove;
        MouseUp -= OnResizeMouseUp;
        NotifyChanged();
    }

    #endregion

    #region 尺寸预设

    /// <summary>应用尺寸预设</summary>
    private void ApplyPreset(string preset)
    {
        _model.SizePreset = preset;
        var (w, h) = preset switch
        {
            "small" => (240.0, 200.0),
            "large" => (420.0, 360.0),
            _ => (320.0, 280.0),
        };
        Width = w;
        Height = h;
        _model.Size.Width = w;
        _model.Size.Height = h;
        OnPropertyChanged(nameof(SizeLabel));
        NotifyChanged();
    }

    #endregion

    #region 折叠

    private void OnTitleDoubleClick(object sender, MouseButtonEventArgs e) => IsCollapsed = !IsCollapsed;

    private void OnCollapseClick(object sender, RoutedEventArgs e) => IsCollapsed = !IsCollapsed;

    private void UpdateCollapseState()
    {
        if (_isCollapsed)
        {
            Height = 36;
            MinHeight = 36;
            MaxHeight = 36;
        }
        else
        {
            MinHeight = 120;
            MaxHeight = double.PositiveInfinity;
            Height = _model.Size.Height;
        }
        NotifyChanged();
    }

    #endregion

    #region 项目管理

    private void ReloadItems()
    {
        ItemsPanel.Children.Clear();

        foreach (var item in _model.Items)
        {
            if (item.IsSeparator)
            {
                ItemsPanel.Children.Add(CreateSeparator());
                continue;
            }
            ItemsPanel.Children.Add(CreateItemButton(item));
        }

        // 目标收纳盒首次同步
        if (_model.IsTarget && _model.IsBound && _model.Items.Count == 0)
            SyncFromDirectory();

        // 临时文件卡从存储目录扫描
        if (_model.IsTemp && _model.Items.Count == 0)
            SyncTempFromDirectory();
    }

    /// <summary>创建图标项按钮（使用真实图标 + fallback）</summary>
    private Button CreateItemButton(CardItem item)
    {
        // 尝试提取真实图标；失败时用 emoji 回退
        object iconContent;
        if (!string.IsNullOrEmpty(item.TargetPath) && item.Type != "url")
        {
            var icon = IconExtractor.ExtractLargeIcon(item.TargetPath)
                       ?? IconExtractor.ExtractSmallIcon(item.TargetPath);
            if (icon != null)
            {
                var img = new Image
                {
                    Source = icon,
                    Width = 22,
                    Height = 22,
                    SnapsToDevicePixels = true
                };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                iconContent = img;
            }
            else
            {
                iconContent = item.Type switch
                {
                    "shortcut" => "⚡", "file" => "📄", "folder" => "📁", "url" => "🌐", _ => "📄"
                };
            }
        }
        else
        {
            iconContent = item.Type switch
            {
                "shortcut" => "⚡", "file" => "📄", "folder" => "📁", "url" => "🌐", _ => "📄"
            };
        }

        var btn = new Button
        {
            Style = (Style)FindResource("CardItemStyle"),
            Width = 64,
            Height = 72,
            Margin = new Thickness(3),
            Content = iconContent,
            Tag = item.Name,
            ToolTip = item.Type == "url" ? item.Url : item.TargetPath
        };

        btn.Click += (s, e) => OnItemClick(item);
        btn.MouseRightButtonDown += (s, e) => OnItemRightClick(item, btn);

        return btn;
    }

    private Border CreateSeparator()
    {
        return new Border
        {
            Width = 56,
            Height = 1,
            Background = (Brush)FindResource("BorderBrush"),
            Margin = new Thickness(8, 4, 8, 4),
            HorizontalAlignment = HorizontalAlignment.Center
        };
    }

    #region 卡片深度导航

    private readonly Stack<string> _navigationStack = new();
    private List<CardItem>? _originalItems;
    private string? _currentBrowsePath;

    private void OnItemClick(CardItem item)
    {
        // 文件夹类型 → 在卡片内深度浏览（仅映射卡片支持）
        if (item.Type == "folder" && _model.IsMapped && !string.IsNullOrWhiteSpace(item.TargetPath)
            && Directory.Exists(item.TargetPath))
        {
            BrowseFolder(item.TargetPath);
            return;
        }

        try
        {
            switch (item.Type)
            {
                case "url":
                    if (!string.IsNullOrWhiteSpace(item.Url))
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                        {
                            FileName = item.Url,
                            UseShellExecute = true
                        });
                    break;
                case "shortcut":
                case "file":
                case "folder":
                    if (!string.IsNullOrWhiteSpace(item.TargetPath))
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                        {
                            FileName = item.TargetPath,
                            UseShellExecute = true
                        });
                    break;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[FloatingCard] 打开失败: {ex.Message}");
        }
    }

    /// <summary>进入文件夹深度浏览</summary>
    private void BrowseFolder(string folderPath)
    {
        if (!Directory.Exists(folderPath)) return;

        // 首次进入导航：保存原始卡片项目
        if (_originalItems == null && _navigationStack.Count == 0)
            _originalItems = _model.Items.ToList();

        _navigationStack.Push(folderPath);
        _currentBrowsePath = folderPath;
        DisplayDirectoryContents(folderPath);
        UpdateNavBar();
    }

    /// <summary>在卡片内显示文件夹内容</summary>
    private void DisplayDirectoryContents(string dirPath)
    {
        if (!Directory.Exists(dirPath)) return;

        ItemsPanel.Children.Clear();

        try
        {
            // 子目录
            foreach (var subDir in Directory.GetDirectories(dirPath))
            {
                var name = Path.GetFileName(subDir);
                var item = new CardItem { Type = "folder", Name = name, TargetPath = subDir };
                ItemsPanel.Children.Add(CreateItemButton(item));
            }

            // 文件
            foreach (var file in Directory.GetFiles(dirPath))
            {
                var name = Path.GetFileName(file);
                var item = new CardItem { Type = "file", Name = name, TargetPath = file };
                ItemsPanel.Children.Add(CreateItemButton(item));
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[FloatingCard] 浏览失败: {ex.Message}");
        }
    }

    /// <summary>返回上级目录</summary>
    private void OnNavBackClick(object sender, RoutedEventArgs e)
    {
        if (_navigationStack.Count <= 1)
        {
            // 回到卡片原始视图
            RestoreCardItems();
            return;
        }

        // 弹出当前目录，回到上一个
        _navigationStack.Pop();
        var parentDir = _navigationStack.Peek();
        _currentBrowsePath = parentDir;
        DisplayDirectoryContents(parentDir);
        UpdateNavBar();
    }

    /// <summary>恢复卡片原始项目列表</summary>
    private void RestoreCardItems()
    {
        _navigationStack.Clear();
        _currentBrowsePath = null;
        _originalItems = null;

        NavBar.Visibility = Visibility.Collapsed;

        // 重新加载原始项目
        ReloadItems();
    }

    /// <summary>更新导航栏状态</summary>
    private void UpdateNavBar()
    {
        NavBar.Visibility = Visibility.Visible;
        NavPathText.Text = _currentBrowsePath ?? "";

        // 只有堆栈深度 > 1 时才显示返回按钮
        BackBtn.Visibility = _navigationStack.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
    }

    #endregion

    private void OnItemRightClick(CardItem item, Button btn)
    {
        var menu = new ContextMenu
        {
            Items =
            {
                new MenuItem { Header = "打开", FontWeight = FontWeights.SemiBold,
                    Icon = new TextBlock { Text = "▶", Margin = new Thickness(0,0,4,0) } }
            }
        };
        ((MenuItem)menu.Items[0]).Click += (s, e) => OnItemClick(item);

        if (item.TargetPath != null)
        {
            var openLoc = new MenuItem
            {
                Header = "打开文件位置",
                Icon = new TextBlock { Text = "📂", Margin = new Thickness(0,0,4,0) }
            };
            openLoc.Click += (s, e) =>
            {
                var dir = Path.GetDirectoryName(item.TargetPath);
                if (dir != null)
                    System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{item.TargetPath}\"");
            };
            menu.Items.Add(openLoc);
        }

        menu.Items.Add(new Separator());

        var removeItem = new MenuItem
        {
            Header = "从卡片移除",
            Icon = new TextBlock { Text = "✕", Foreground = (Brush)FindResource("DangerBrush"), Margin = new Thickness(0,0,4,0) }
        };
        removeItem.Click += (s, e) => { _model.Items.Remove(item); ReloadItems(); NotifyChanged(); };
        menu.Items.Add(removeItem);

        if (_model.IsTarget && _model.IsBound && item.TargetPath != null &&
            (item.Type == "file" || item.Type == "folder"))
        {
            var deleteFile = new MenuItem
            {
                Header = "删除源文件（到回收站）",
                Foreground = (Brush)FindResource("DangerBrush"),
                Icon = new TextBlock { Text = "🗑", Margin = new Thickness(0,0,4,0) }
            };
            deleteFile.Click += (s, e) =>
            {
                _syncService.DeleteFile(item.TargetPath);
                _model.Items.Remove(item);
                ReloadItems();
                NotifyChanged();
            };
            menu.Items.Add(deleteFile);
        }

        btn.ContextMenu = menu;
        menu.IsOpen = true;
    }

    private void SyncFromDirectory()
    {
        if (!_model.IsBound) return;
        var files = _syncService.ScanDirectory(_model.BindPath!);
        _model.Items.Clear();
        foreach (var filePath in files)
            _model.Items.Add(CardItem.FromPath(filePath));
        ReloadItems();
    }

    /// <summary>从临时文件存储目录同步</summary>
    private void SyncTempFromDirectory()
    {
        var dir = GetTempStoragePath();
        if (!Directory.Exists(dir)) return;

        var files = Directory.GetFiles(dir).Concat(Directory.GetDirectories(dir));
        _model.Items.Clear();
        foreach (var f in files)
            _model.Items.Add(CardItem.FromPath(f));
        ReloadItems();
    }

    private void OnSyncContentChanged(string cardId)
    {
        if (cardId != _model.Id) return;

        // 窗口已关闭时 Dispatcher 已关闭，跳过同步避免 TaskCanceledException
        if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;

        // 用 BeginInvoke 非阻塞投递到 UI 线程，不阻塞定时器回调线程
        _ = Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(SyncFromDirectory));
    }

    #endregion

    #region 添加项目

    private void OnCardDragEnter(object sender, DragEventArgs e) => SetFileDropEffect(e);

    private void OnCardDragOver(object sender, DragEventArgs e) => SetFileDropEffect(e);

    private async void OnCardDrop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            return;
        }

        var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
        if (paths is { Length: > 0 })
            await AddPathsToCard(paths);

        e.Handled = true;
    }

    private static void SetFileDropEffect(DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnAddItemClick(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();

        var addFile = new MenuItem { Header = "添加文件/快捷方式...", Icon = new TextBlock { Text = "📄", Margin = new Thickness(0,0,4,0) } };
        addFile.Click += async (s, args) => await AddFileItem();
        menu.Items.Add(addFile);

        var addFolder = new MenuItem { Header = "添加文件夹...", Icon = new TextBlock { Text = "📁", Margin = new Thickness(0,0,4,0) } };
        addFolder.Click += (s, args) => AddFolderItem();
        menu.Items.Add(addFolder);

        var addUrl = new MenuItem { Header = "添加网址...", Icon = new TextBlock { Text = "🌐", Margin = new Thickness(0,0,4,0) } };
        addUrl.Click += (s, args) => AddUrlItem();
        menu.Items.Add(addUrl);

        menu.Items.Add(new Separator());

        var addSep = new MenuItem { Header = "添加分隔线" };
        addSep.Click += (s, args) =>
        {
            _model.Items.Add(new CardItem { Type = "separator", Name = "---" });
            ReloadItems();
            NotifyChanged();
        };
        menu.Items.Add(addSep);

        if (_model.IsTarget)
        {
            menu.Items.Add(new Separator());
            var syncNow = new MenuItem { Header = "从目录同步", Icon = new TextBlock { Text = "🔄", Margin = new Thickness(0,0,4,0) } };
            syncNow.Click += (s, args) => SyncFromDirectory();
            menu.Items.Add(syncNow);
        }

        if (_model.IsTemp)
        {
            menu.Items.Add(new Separator());
            var cleanUp = new MenuItem
            {
                Header = "一键清理...",
                Foreground = (Brush)FindResource("DangerBrush"),
                Icon = new TextBlock { Text = "🗑", Margin = new Thickness(0,0,4,0) }
            };
            cleanUp.Click += (s, args) => OnCleanUpTemp();
            menu.Items.Add(cleanUp);

            var transfer = new MenuItem
            {
                Header = "一键转移到...",
                Icon = new TextBlock { Text = "📦", Margin = new Thickness(0,0,4,0) }
            };
            transfer.Click += (s, args) => OnTransferTemp();
            menu.Items.Add(transfer);
        }

        menu.IsOpen = true;
    }

    private async System.Threading.Tasks.Task AddFileItem()
    {
        var dialog = new OpenFileDialog
        {
            Title = "选择文件或快捷方式",
            Multiselect = true,
            Filter = "所有文件 (*.*)|*.*|快捷方式 (*.lnk)|*.lnk|可执行文件 (*.exe)|*.exe"
        };

        if (dialog.ShowDialog() != true) return;

        await AddPathsToCard(dialog.FileNames);
    }

    private async System.Threading.Tasks.Task AddPathsToCard(IEnumerable<string> paths)
    {
        var failures = new List<string>();

        foreach (var filePath in paths)
        {
            if (!File.Exists(filePath) && !Directory.Exists(filePath))
            {
                failures.Add($"{filePath}：路径不存在");
                continue;
            }

            if (_model.IsTarget && _model.IsBound)
            {
                var syncMode = _model.SyncMode == "move" ? SyncMode.Move : SyncMode.Copy;
                var destPath = await _syncService.AddPathToTargetCard(_model.Id, filePath, syncMode);
                if (destPath != null)
                    _model.Items.Add(CardItem.FromPath(destPath));
                else
                    failures.Add($"{filePath}：复制到目标目录失败");
            }
            else if (_model.IsTemp)
            {
                var destDir = GetTempStoragePath();
                var destPath = Path.Combine(destDir, Path.GetFileName(filePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)));
                try
                {
                    if (File.Exists(filePath))
                        File.Copy(filePath, destPath, overwrite: true);
                    else
                        CopyDirectory(filePath, destPath, overwrite: true);
                    _model.Items.Add(CardItem.FromPath(destPath));
                }
                catch (Exception ex)
                {
                    failures.Add($"{filePath}：{ex.Message}");
                }
            }
            else
            {
                _model.Items.Add(CardItem.FromPath(filePath));
            }
        }

        ReloadItems();
        NotifyChanged();

        if (failures.Count > 0)
        {
            MessageBox.Show(
                "部分项目添加失败：\n\n" + string.Join("\n", failures.Take(6)),
                "添加项目",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private async void AddFolderItem()
    {
        var dialog = new System.Windows.Forms.FolderBrowserDialog { Description = "选择文件夹" };
        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            await AddPathsToCard(new[] { dialog.SelectedPath });
        }
    }

    private void AddUrlItem()
    {
        var input = new TextInputDialog("添加网址", "网址:", "https://");
        if (input.ShowDialog() == true)
        {
            _model.Items.Add(CardItem.FromUrl(input.InputText, input.InputText));
            ReloadItems();
            NotifyChanged();
        }
    }

    /// <summary>一键清理临时文件</summary>
    private void OnCleanUpTemp()
    {
        var dir = GetTempStoragePath();
        if (!Directory.Exists(dir) || _model.Items.Count == 0)
        {
            MessageBox.Show("临时文件卡是空的。", "清理", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var fileList = string.Join("\n", _model.Items
            .Where(i => i.TargetPath != null && (File.Exists(i.TargetPath) || Directory.Exists(i.TargetPath)))
            .Select(i => $"  • {i.Name}"));

        var result = MessageBox.Show(
            $"确定清理以下 {_model.Items.Count} 个临时文件？\n\n{fileList}\n\n文件将被移到回收站。",
            "清理临时文件",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (result != MessageBoxResult.Yes) return;

        foreach (var item in _model.Items)
        {
            if (item.TargetPath == null) continue;
            try
            {
                if (File.Exists(item.TargetPath))
                {
                    Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(
                        item.TargetPath,
                        Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                        Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                }
                else if (Directory.Exists(item.TargetPath))
                {
                    Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(
                        item.TargetPath,
                        Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                        Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[FloatingCard] 清理临时项目失败: {ex.Message}");
            }
        }
        _model.Items.Clear();
        ReloadItems();
        NotifyChanged();
    }

    /// <summary>一键转移临时文件到指定目录</summary>
    private void OnTransferTemp()
    {
        if (_model.Items.Count == 0)
        {
            MessageBox.Show("临时文件卡是空的。", "转移", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "选择目标目录（文件将被移动到该目录）"
        };
        if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;

        var destDir = dialog.SelectedPath;
        int moved = 0;

        foreach (var item in _model.Items.ToList())
        {
            if (item.TargetPath != null && (File.Exists(item.TargetPath) || Directory.Exists(item.TargetPath)))
            {
                try
                {
                    var dest = Path.Combine(destDir, Path.GetFileName(item.TargetPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)));
                    if (File.Exists(item.TargetPath))
                        File.Move(item.TargetPath, dest, overwrite: false);
                    else
                        Directory.Move(item.TargetPath, dest);
                    _model.Items.Remove(item);
                    moved++;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[FloatingCard] 转移临时项目失败: {ex.Message}");
                }
            }
        }

        MessageBox.Show(
            $"已转移 {moved} 个文件到\n{destDir}",
            "转移完成",
            MessageBoxButton.OK,
            MessageBoxImage.Information);

        ReloadItems();
        NotifyChanged();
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

    #endregion

    #region 保存

    private void SavePosition()
    {
        _model.Position.X = Left;
        _model.Position.Y = Top;
    }

    private void NotifyChanged() => CardChanged?.Invoke(this);

    #endregion

    #region 关闭

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosed(EventArgs e)
    {
        if (_model.IsTarget)
        {
            _syncService.CardContentChanged -= OnSyncContentChanged;
            _syncService.UnregisterCard(_model.Id);
        }
        CardClosed?.Invoke(this);
        base.OnClosed(e);
    }

    #endregion

    #region 菜单（含尺寸预设）

    private void OnMenuClick(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();

        // 重命名
        var rename = new MenuItem { Header = "重命名", Icon = new TextBlock { Text = "✎", Margin = new Thickness(0,0,4,0) } };
        rename.Click += (s, args) =>
        {
            var input = new TextInputDialog("重命名卡片", "名称:", _model.Name);
            if (input.ShowDialog() == true)
            {
                CardName = input.InputText;
                NotifyChanged();
            }
        };
        menu.Items.Add(rename);

        // ── 尺寸预设 ──
        var sizeMenu = new MenuItem
        {
            Header = $"尺寸（{SizeLabel}）",
            Icon = new TextBlock { Text = "▦", Margin = new Thickness(0,0,4,0) }
        };

        var sizeSmall = new MenuItem { Header = "小（240×200）", IsCheckable = true, IsChecked = _model.SizePreset == "small" };
        sizeSmall.Click += (s, args) => ApplyPreset("small");
        sizeMenu.Items.Add(sizeSmall);

        var sizeMedium = new MenuItem { Header = "中（320×280）", IsCheckable = true, IsChecked = _model.SizePreset == "medium" };
        sizeMedium.Click += (s, args) => ApplyPreset("medium");
        sizeMenu.Items.Add(sizeMedium);

        var sizeLarge = new MenuItem { Header = "大（420×360）", IsCheckable = true, IsChecked = _model.SizePreset == "large" };
        sizeLarge.Click += (s, args) => ApplyPreset("large");
        sizeMenu.Items.Add(sizeLarge);

        menu.Items.Add(sizeMenu);

        // ── 目标收纳盒绑定设置 ──
        if (_model.IsTarget)
        {
            var bind = new MenuItem { Header = "设置绑定目录...", Icon = new TextBlock { Text = "📂", Margin = new Thickness(0,0,4,0) } };
            bind.Click += (s, args) =>
            {
                var dialog = new System.Windows.Forms.FolderBrowserDialog
                {
                    Description = "选择绑定的物理目录",
                    SelectedPath = _model.BindPath ?? ""
                };
                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    _model.BindPath = dialog.SelectedPath;
                    BindPathBar.Visibility = Visibility.Visible;
                    BindPathText.Text = _model.BindPath;
                    _syncService.UnregisterCard(_model.Id);
                    _syncService.RegisterCard(_model);
                    SyncFromDirectory();
                    NotifyChanged();
                }
            };
            menu.Items.Add(bind);
        }

        // ── 更改类型 ──
        var changeType = new MenuItem
        {
            Header = "更改类型",
            Icon = new TextBlock { Text = "🔄", Margin = new Thickness(0,0,4,0) }
        };
        var toMapping = new MenuItem
        {
            Header = "映射收纳盒",
            IsCheckable = true,
            IsChecked = _model.IsMapped
        };
        toMapping.Click += (s, args) => ChangeCardType("mapping");
        changeType.Items.Add(toMapping);

        var toTarget = new MenuItem
        {
            Header = "目标收纳盒",
            IsCheckable = true,
            IsChecked = _model.IsTarget
        };
        toTarget.Click += (s, args) => ChangeCardType("target");
        changeType.Items.Add(toTarget);

        var toTemp = new MenuItem
        {
            Header = "临时文件卡",
            IsCheckable = true,
            IsChecked = _model.IsTemp
        };
        toTemp.Click += (s, args) => ChangeCardType("temp");
        changeType.Items.Add(toTemp);
        menu.Items.Add(changeType);

        var colorMenu = new MenuItem
        {
            Header = "卡片颜色",
            Icon = new TextBlock { Text = "🎨", Margin = new Thickness(0,0,4,0) }
        };
        AddAccentColorItem(colorMenu, "蓝色", "#2563EB");
        AddAccentColorItem(colorMenu, "青绿", "#0F766E");
        AddAccentColorItem(colorMenu, "橙色", "#C2410C");
        AddAccentColorItem(colorMenu, "红色", "#B91C1C");
        AddAccentColorItem(colorMenu, "靛蓝", "#4F46E5");
        menu.Items.Add(colorMenu);

        var styleMenu = new MenuItem
        {
            Header = "卡片样式",
            Icon = new TextBlock { Text = "◫", Margin = new Thickness(0,0,4,0) }
        };
        AddAppearanceStyleItem(styleMenu, "玻璃", "glass");
        AddAppearanceStyleItem(styleMenu, "纯色", "solid");
        AddAppearanceStyleItem(styleMenu, "线框", "outline");
        menu.Items.Add(styleMenu);

        // ── 临时文件卡：自定义存储路径 ──
        if (_model.IsTemp)
        {
            var setPath = new MenuItem { Header = "设置存储路径...", Icon = new TextBlock { Text = "📋", Margin = new Thickness(0,0,4,0) } };
            setPath.Click += (s, args) =>
            {
                var dialog = new System.Windows.Forms.FolderBrowserDialog
                {
                    Description = "选择临时文件存储目录",
                    SelectedPath = _model.TempPath ?? ""
                };
                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    _model.TempPath = dialog.SelectedPath;
                    BindPathText.Text = $"📋 {_model.TempPath}";
                    SyncTempFromDirectory();
                    NotifyChanged();
                }
            };
            menu.Items.Add(setPath);

            var cleanUp = new MenuItem
            {
                Header = "一键清理...",
                Foreground = (Brush)FindResource("DangerBrush"),
                Icon = new TextBlock { Text = "🗑", Margin = new Thickness(0,0,4,0) }
            };
            cleanUp.Click += (s, args) => OnCleanUpTemp();
            menu.Items.Add(cleanUp);

            var transfer = new MenuItem
            {
                Header = "一键转移到...",
                Icon = new TextBlock { Text = "📦", Margin = new Thickness(0,0,4,0) }
            };
            transfer.Click += (s, args) => OnTransferTemp();
            menu.Items.Add(transfer);
        }

        menu.Items.Add(new Separator());

        // 置顶
        var topmost = new MenuItem { Header = "置顶显示", IsCheckable = true, IsChecked = Topmost };
        topmost.Click += (s, args) =>
        {
            Topmost = topmost.IsChecked;
            if (_windowHandle != IntPtr.Zero)
                WindowInterop.SetTopmost(_windowHandle, topmost.IsChecked);
        };
        menu.Items.Add(topmost);

        // 透明度
        var opacity = new MenuItem { Header = "透明度调节" };
        var slider = new Slider
        {
            Minimum = 0.3, Maximum = 1.0, Value = Opacity,
            Width = 120, Margin = new Thickness(4)
        };
        slider.ValueChanged += (s, args) =>
        {
            Opacity = slider.Value;
            _model.Opacity = slider.Value;
            NotifyChanged();
        };
        opacity.Items.Add(new ContentControl { Content = slider });
        menu.Items.Add(opacity);

        menu.Items.Add(new Separator());

        // 删除
        var delete = new MenuItem
        {
            Header = "删除卡片",
            Foreground = (Brush)FindResource("DangerBrush"),
            Icon = new TextBlock { Text = "🗑", Margin = new Thickness(0,0,4,0) }
        };
        delete.Click += (s, args) =>
        {
            var result = MessageBox.Show(
                $"确定删除“{_model.Name}”吗？\n卡片内的快捷方式不受影响。",
                "删除卡片",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (result == MessageBoxResult.Yes)
                CardDeleteRequested?.Invoke(this);
        };
        menu.Items.Add(delete);

        menu.IsOpen = true;
    }

    private void AddAccentColorItem(ItemsControl menu, string label, string colorHex)
    {
        var item = new MenuItem
        {
            Header = label,
            IsCheckable = true,
            IsChecked = string.Equals(_model.AccentColor, colorHex, StringComparison.OrdinalIgnoreCase),
            Icon = new Border
            {
                Width = 12,
                Height = 12,
                CornerRadius = new CornerRadius(6),
                Background = new SolidColorBrush(ParseAccentColor(colorHex)),
                Margin = new Thickness(0, 0, 4, 0)
            }
        };
        item.Click += (_, _) =>
        {
            _model.AccentColor = colorHex;
            ApplyAppearance();
            NotifyChanged();
        };
        menu.Items.Add(item);
    }

    private void AddAppearanceStyleItem(ItemsControl menu, string label, string style)
    {
        var item = new MenuItem
        {
            Header = label,
            IsCheckable = true,
            IsChecked = string.Equals(_model.AppearanceStyle, style, StringComparison.OrdinalIgnoreCase)
        };
        item.Click += (_, _) =>
        {
            _model.AppearanceStyle = style;
            ApplyAppearance();
            NotifyChanged();
        };
        menu.Items.Add(item);
    }

    #endregion

    #region INotifyPropertyChanged

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    #endregion
}
