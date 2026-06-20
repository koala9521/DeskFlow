using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DeskFlow.Features.Common;
using DeskFlow.Features.Settings;

namespace DeskFlow.Controls;

/// <summary>
/// 侧边栏 DockBar — 完美贴合屏幕边缘，显示真实软件图标。
/// Phase 2 重构：边缘贴合 + IconExtractor 真实图标。
/// </summary>
public partial class DockBar : Window, INotifyPropertyChanged
{
    private const double CollapsedThickness = 10;
    private readonly DispatcherTimer _autoHideTimer;
    private bool _isExpanded = true;
    private string _dockPosition = "left";
    private double _dockWidth = 64;
    private bool _autoHideEnabled;
    private IntPtr _windowHandle;
    private Storyboard? _activeLayoutStoryboard;

    /// <summary>侧边栏项目列表（带图标绑定）</summary>
    public ObservableCollection<DockItemViewModel> Items { get; } = new();

    /// <summary>卡片缩略图列表（在分隔线下方显示）</summary>
    public ObservableCollection<CardThumbnailViewModel> CardThumbnails { get; } = new();

    /// <summary>项目列表变更事件（外部持久化用）</summary>
    public event Action? ItemsChanged;

    /// <summary>请求打开控制面板</summary>
    public event Action? RequestOpenSettings;

    /// <summary>请求切换卡片可见状态</summary>
    public event Action<string>? CardThumbnailClicked;

    /// <summary>请求从缩略图拖出显示浮动卡片（拖到侧边栏外部时触发）</summary>
    public event Action<string>? CardThumbnailDragOut;

    /// <summary>是否展开</summary>
    public bool IsExpanded
    {
        get => _isExpanded;
        set { _isExpanded = value; OnPropertyChanged(); UpdateDockLayout(); }
    }

    /// <summary>停靠位置</summary>
    public string DockPosition
    {
        get => _dockPosition;
        set
        {
            _dockPosition = value;
            OnPropertyChanged();
            UpdatePanelOrientation();
            RepositionWindow();
        }
    }

    /// <summary>侧边栏宽度（像素），窄=48 / 宽=64</summary>
    public double DockWidth
    {
        get => _dockWidth;
        set { _dockWidth = value; OnPropertyChanged(); RepositionWindow(); }
    }

    /// <summary>自动隐藏已启用</summary>
    public bool AutoHideEnabled
    {
        get => _autoHideEnabled;
        set { _autoHideEnabled = value; OnPropertyChanged(); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public DockBar()
    {
        InitializeComponent();
        DataContext = this;

        _autoHideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        _autoHideTimer.Tick += OnAutoHideTick;

        Loaded += OnLoaded;
        ContentRendered += OnContentRendered;
        MouseEnter += OnMouseEnter;
        MouseLeave += OnMouseLeave;

        // 卡片缩略图内部拖放：标记为内部 drop，不触发拖出事件
        CardThumbnailList.Drop += OnThumbnailInternalDrop;
        CardThumbnailList.PreviewDragOver += OnThumbnailPreviewDragOver;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _windowHandle = new WindowInteropHelper(this).Handle;

        // 应用主题
        var configService = new ConfigService();
        var config = configService.Load();
        ThemeManager.ApplyToAllWindows(config.Settings.ThemeEnum, config.Settings.AccentColor);
        ThemeManager.ApplyTheme(this, config.Settings.ThemeEnum);

        // 初始布局方向
        UpdatePanelOrientation();
        RepositionWindow();
    }

    private void OnContentRendered(object? sender, EventArgs e)
    {
        var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(400))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        BeginAnimation(OpacityProperty, fadeIn);
    }

    #region 边缘贴合定位（DPI 感知）

    /// <summary>获取当前屏幕 DPI 缩放比</summary>
    private double GetDpiScale()
    {
        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget != null)
            return source.CompositionTarget.TransformToDevice.M11;
        return 1.0;
    }

    /// <summary>根据停靠位置重新定位窗口，完美贴合屏幕边缘</summary>
    public void RepositionWindow()
    {
        StopActiveAnimations();

        // Screen.Bounds 是物理像素，WPF Window 坐标是 DIP，需转换
        var currentWidth = Width > 0 ? Width : (_dockPosition is "left" or "right" ? _dockWidth : SystemParameters.PrimaryScreenWidth / GetDpiScale());
        var currentHeight = Height > 0 ? Height : (_dockPosition is "left" or "right" ? SystemParameters.PrimaryScreenHeight / GetDpiScale() : _dockWidth);
        var screenBounds = WindowInterop.GetNearestScreenBounds(Left, Top, currentWidth, currentHeight);
        double dpi = GetDpiScale();

        double dipLeft = screenBounds.Left / dpi;
        double dipTop = screenBounds.Top / dpi;
        double dipWidth = screenBounds.Width / dpi;
        double dipHeight = screenBounds.Height / dpi;

        double x, y, w, h;
        var targetThickness = _isExpanded ? _dockWidth : CollapsedThickness;

        switch (_dockPosition)
        {
            case "left":
                x = dipLeft; y = dipTop;
                w = targetThickness; h = dipHeight;
                break;
            case "right":
                x = dipLeft + dipWidth - targetThickness; y = dipTop;
                w = targetThickness; h = dipHeight;
                break;
            case "top":
                x = dipLeft; y = dipTop;
                w = dipWidth; h = targetThickness;
                break;
            case "bottom":
                x = dipLeft; y = dipTop + dipHeight - targetThickness;
                w = dipWidth; h = targetThickness;
                break;
            default:
                return;
        }

        Left = x;
        Top = y;
        Width = w;
        Height = h;

        WindowInterop.SetTopmost(_windowHandle, true);
    }

    #endregion

    #region 布局方向切换

    /// <summary>根据停靠位置切换布局方向和元素可见性</summary>
    private void UpdatePanelOrientation()
    {
        bool vertical = _dockPosition is "left" or "right";

        // ScrollViewer 滚动方向
        IconScrollViewer.VerticalScrollBarVisibility = vertical
            ? ScrollBarVisibility.Auto
            : ScrollBarVisibility.Disabled;
        IconScrollViewer.HorizontalScrollBarVisibility = vertical
            ? ScrollBarVisibility.Disabled
            : ScrollBarVisibility.Auto;

        // ItemsControl 内面板方向 + 对齐
        var factory = new FrameworkElementFactory(typeof(StackPanel));
        if (vertical)
        {
            // 左/右：垂直排列，默认填充
            factory.SetValue(StackPanel.OrientationProperty, Orientation.Vertical);
            IconList.HorizontalAlignment = HorizontalAlignment.Stretch;
            IconList.VerticalAlignment = VerticalAlignment.Stretch;
        }
        else
        {
            // 上/下：水平排列，居中分布
            factory.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            IconList.HorizontalAlignment = HorizontalAlignment.Center;
            IconList.VerticalAlignment = VerticalAlignment.Center;
        }
        IconList.ItemsPanel = new ItemsPanelTemplate { VisualTree = factory };

        // 水平模式（上/下）隐藏指示条和底栏，释放垂直空间
        IndicatorBar.Visibility = vertical ? Visibility.Visible : Visibility.Collapsed;
        SettingsBar.Visibility = vertical ? Visibility.Visible : Visibility.Collapsed;
    }

    #endregion

    #region 图标加载

    /// <summary>加载并刷新侧边栏图标列表（自动提取真实图标）</summary>
    public void LoadItems(IEnumerable<DockItem> items)
    {
        Items.Clear();

        foreach (var item in items)
        {
            var vm = new DockItemViewModel(item);
            var icon = IconExtractor.ExtractLargeIcon(item.TargetPath)
                       ?? IconExtractor.ExtractExtraLargeIcon(item.TargetPath)
                       ?? IconExtractor.ExtractSmallIcon(item.TargetPath);
            vm.IconSource = icon ?? CreateFallbackIcon(item.Name);
            Items.Add(vm);
        }
    }

    /// <summary>将当前侧边栏项目导出为 DockItem 列表（用于持久化）</summary>
    public List<DockItem> GetItems()
    {
        return Items.Select(vm => new DockItem
        {
            Name = vm.Name,
            TargetPath = vm.TargetPath,
            Hotkey = vm.Hotkey
        }).ToList();
    }

    /// <summary>真实图标提取失败时，生成带首字母的紫色圆形占位图标</summary>
    private static ImageSource? CreateFallbackIcon(string name)
    {
        try
        {
            int size = 32;
            var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            var visual = new DrawingVisual();
            using (var ctx = visual.RenderOpen())
            {
                ctx.DrawEllipse(
                    new SolidColorBrush(Color.FromArgb(0x33, 0x8B, 0x5C, 0xF6)),
                    null,
                    new System.Windows.Point(size / 2.0, size / 2.0),
                    size / 2.0 - 1, size / 2.0 - 1);

                if (!string.IsNullOrEmpty(name))
                {
                    var letter = name.Length > 0 ? name[..1].ToUpperInvariant() : "?";
                    var ft = new FormattedText(letter,
                        System.Globalization.CultureInfo.CurrentCulture,
                        FlowDirection.LeftToRight,
                        new Typeface("Segoe UI Semibold"), 14,
                        Brushes.White, 1.0);
                    ctx.DrawText(ft, new System.Windows.Point(
                        (size - ft.Width) / 2.0,
                        (size - ft.Height) / 2.0));
                }
            }
            bitmap.Render(visual);
            bitmap.Freeze();
            return bitmap;
        }
        catch { return null; }
    }

    #endregion

    #region 展开/收起

    public void ToggleExpand() => IsExpanded = !IsExpanded;

    private void UpdateDockLayout()
    {
        StopActiveAnimations();
        // 终止所有正在运行的动画，避免叠加冲突
        BeginAnimation(WidthProperty, null);
        BeginAnimation(HeightProperty, null);
        BeginAnimation(LeftProperty, null);
        BeginAnimation(TopProperty, null);

        double targetSize = _isExpanded ? _dockWidth : CollapsedThickness;
        bool isVerticalDock = _dockPosition is "left" or "right";
        double fromSize = isVerticalDock ? Width : Height;

        if (Math.Abs(fromSize - targetSize) < 0.5)
            return;

        var duration = TimeSpan.FromMilliseconds(_isExpanded ? 160 : 180);
        var easing = new CubicEase { EasingMode = EasingMode.EaseOut };

        // 用 Storyboard 并行执行尺寸 + 位置动画，单个 Completed 收尾
        var sb = new Storyboard();

        // 尺寸变化
        var sizeAnim = new DoubleAnimation(fromSize, targetSize, duration) { EasingFunction = easing };
        Storyboard.SetTargetProperty(sizeAnim, new PropertyPath(isVerticalDock ? nameof(Width) : nameof(Height)));
        sb.Children.Add(sizeAnim);

        // 右侧收缩：Left 右移；底部收缩：Top 下移
        double delta = targetSize - fromSize;
        double finalLeft = Left;
        double finalTop = Top;

        if (_dockPosition == "right" && isVerticalDock)
        {
            finalLeft = Left - delta;
            var leftAnim = new DoubleAnimation(Left, finalLeft, duration) { EasingFunction = easing };
            Storyboard.SetTargetProperty(leftAnim, new PropertyPath(nameof(Left)));
            sb.Children.Add(leftAnim);
        }
        else if (_dockPosition == "bottom" && !isVerticalDock)
        {
            finalTop = Top - delta;
            var topAnim = new DoubleAnimation(Top, finalTop, duration) { EasingFunction = easing };
            Storyboard.SetTargetProperty(topAnim, new PropertyPath(nameof(Top)));
            sb.Children.Add(topAnim);
        }

        // 动画完成：冻结最终值（WPF 动画会保持"动画化"状态）
        sb.Completed += (_, _) =>
        {
            Width = isVerticalDock ? targetSize : Width;
            Height = isVerticalDock ? Height : targetSize;
            Left = finalLeft;
            Top = finalTop;
            _activeLayoutStoryboard = null;
        };

        _activeLayoutStoryboard = sb;
        sb.Begin(this, isControllable: true);
    }

    private void OnMouseEnter(object sender, MouseEventArgs e)
    {
        _autoHideTimer.Stop();
        if (_autoHideEnabled && !_isExpanded)
            ExpandDock();
    }

    private void OnMouseLeave(object sender, MouseEventArgs e)
    {
        if (_autoHideEnabled && _isExpanded)
            _autoHideTimer.Start();
    }

    private void OnAutoHideTick(object? sender, EventArgs e)
    {
        _autoHideTimer.Stop();
        var mousePos = Mouse.GetPosition(this);
        if (mousePos.X < 0 || mousePos.Y < 0 ||
            mousePos.X > ActualWidth || mousePos.Y > ActualHeight)
        {
            CollapseDock();
        }
    }

    private void ExpandDock()
    {
        if (_isExpanded)
            return;

        IsExpanded = true;
    }

    private void CollapseDock()
    {
        if (!_isExpanded)
            return;

        IsExpanded = false;
    }

    private void StopActiveAnimations()
    {
        _activeLayoutStoryboard?.Stop(this);
        _activeLayoutStoryboard = null;
    }

    #endregion

    #region 交互事件

    private void OnDockItemClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement element && element.Tag is string name)
        {
            var item = Items.FirstOrDefault(i => i.Name == name);
            if (item?.TargetPath != null)
            {
                try
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = item.TargetPath,
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[DockBar] 启动失败: {ex.Message}");
                }
            }
        }
    }

    private void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        RequestOpenSettings?.Invoke();
    }

    #endregion

    #region 拖放支持

    private void OnDragEnter(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
            DragHighlight.Visibility = Visibility.Visible;
            DragHighlight.Opacity = 0;
            var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(150));
            DragHighlight.BeginAnimation(OpacityProperty, fadeIn);
        }
        else
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
        }
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
            if (!_isExpanded)
                IsExpanded = true;

            // 显示插入位置指示器
            var dropPos = e.GetPosition(IconList);
            var targetIndex = GetInsertIndex(dropPos);
            ShowDropIndicator(targetIndex);
        }
        else
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
        }
    }

    private void OnDragLeave(object sender, DragEventArgs e)
    {
        DropIndicator.Visibility = Visibility.Collapsed;
        var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(200));
        fadeOut.Completed += (_, _) => DragHighlight.Visibility = Visibility.Collapsed;
        DragHighlight.BeginAnimation(OpacityProperty, fadeOut);
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        DragHighlight.Visibility = Visibility.Collapsed;
        DropIndicator.Visibility = Visibility.Collapsed;

        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;

        var files = (string[])e.Data.GetData(DataFormats.FileDrop);
        if (files == null || files.Length == 0) return;

        // 计算插入位置
        var dropPos = e.GetPosition(IconList);
        var insertIndex = GetInsertIndex(dropPos);

        foreach (var path in files)
        {
            if (string.IsNullOrWhiteSpace(path)) continue;

            var name = Path.GetFileNameWithoutExtension(path);
            if (string.IsNullOrWhiteSpace(name))
                name = Path.GetFileName(path);

            if (Items.Any(vm => string.Equals(vm.TargetPath, path, StringComparison.OrdinalIgnoreCase)))
                continue;

            var newItem = new DockItem { Name = name, TargetPath = path };
            var vm = new DockItemViewModel(newItem);

            var icon = IconExtractor.ExtractLargeIcon(path)
                       ?? IconExtractor.ExtractExtraLargeIcon(path)
                       ?? IconExtractor.ExtractSmallIcon(path);
            vm.IconSource = icon ?? CreateFallbackIcon(name);

            // 插入到指定位置
            if (insertIndex >= 0 && insertIndex <= Items.Count)
                Items.Insert(insertIndex, vm);
            else
                Items.Add(vm);

            insertIndex++; // 多文件连续插入
        }

        ItemsChanged?.Invoke();
        e.Handled = true;
    }

    #endregion

    #region 拖动排序

    private Point _dragStartPoint;
    private bool _isDragging;
    private DockItemViewModel? _dragItem;

    private void OnIconListMouseDown(object sender, MouseButtonEventArgs e)
    {
        _dragStartPoint = e.GetPosition(IconList);
        _isDragging = false;
        _dragItem = GetItemAtPoint(e.GetPosition(IconList));
    }

    private void OnIconListMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _dragItem == null)
            return;

        var pos = e.GetPosition(IconList);
        if (_isDragging || (Math.Abs(pos.X - _dragStartPoint.X) < 5 && Math.Abs(pos.Y - _dragStartPoint.Y) < 5))
            return;

        _isDragging = true;

        var data = new DataObject("DockItem", _dragItem);
        DragDrop.DoDragDrop(IconList, data, DragDropEffects.Move);
        _isDragging = false;
        DropIndicator.Visibility = Visibility.Collapsed;
    }

    private void OnIconListDragOver(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent("DockItem"))
        {
            e.Effects = DragDropEffects.None;
            return;
        }

        e.Effects = DragDropEffects.Move;
        e.Handled = true;

        var dropPos = e.GetPosition(IconList);
        var targetIndex = GetInsertIndex(dropPos);
        ShowDropIndicator(targetIndex);
    }

    private void OnIconListDrop(object sender, DragEventArgs e)
    {
        DropIndicator.Visibility = Visibility.Collapsed;

        if (!e.Data.GetDataPresent("DockItem") || e.Data.GetData("DockItem") is not DockItemViewModel draggedItem)
            return;

        var dropPos = e.GetPosition(IconList);
        var targetIndex = GetInsertIndex(dropPos);
        var sourceIndex = Items.IndexOf(draggedItem);

        if (sourceIndex < 0 || targetIndex < 0)
            return;

        if (sourceIndex == targetIndex || sourceIndex == targetIndex - 1)
            return;

        if (sourceIndex < targetIndex)
            targetIndex--;

        Items.Move(sourceIndex, targetIndex);
        ItemsChanged?.Invoke();
        e.Handled = true;
    }

    private void OnIconListDragLeave(object sender, DragEventArgs e)
    {
        DropIndicator.Visibility = Visibility.Collapsed;
    }

    private DockItemViewModel? GetItemAtPoint(Point point)
    {
        var element = IconList.InputHitTest(point) as DependencyObject;
        while (element != null && element != IconList)
        {
            if (element is ContentPresenter presenter && presenter.Content is DockItemViewModel vm)
                return vm;
            element = VisualTreeHelper.GetParent(element);
        }
        return null;
    }

    private int GetInsertIndex(Point dropPos)
    {
        bool vertical = _dockPosition is "left" or "right";
        double offset = 0;
        int count = Items.Count;

        for (int i = 0; i < count; i++)
        {
            var container = IconList.ItemContainerGenerator.ContainerFromIndex(i) as ContentPresenter;
            if (container == null) break;
            double itemSize = vertical
                ? (container.ActualHeight > 0 ? container.ActualHeight : 54)
                : (container.ActualWidth > 0 ? container.ActualWidth : 54);
            var pointer = vertical ? dropPos.Y : dropPos.X;
            if (pointer < offset + itemSize / 2)
                return i;
            offset += itemSize + 6;
        }
        return count;
    }

    private void ShowDropIndicator(int index)
    {
        if (index < 0 || index > Items.Count)
        {
            DropIndicator.Visibility = Visibility.Collapsed;
            return;
        }

        bool vertical = _dockPosition is "left" or "right";
        double offset = 0;
        for (int i = 0; i < index && i < Items.Count; i++)
        {
            var container = IconList.ItemContainerGenerator.ContainerFromIndex(i) as ContentPresenter;
            if (container != null)
                offset += (vertical ? container.ActualHeight : container.ActualWidth) + 6;
            else
                offset += 54 + 6;
        }

        if (index == 0)
            offset = 0;
        else if (index >= Items.Count)
        {
            offset -= 6;
        }

        if (vertical)
        {
            DropIndicator.Width = 4;
            DropIndicator.Height = 40;
            DropIndicator.HorizontalAlignment = HorizontalAlignment.Left;
            DropIndicator.VerticalAlignment = VerticalAlignment.Top;
            DropIndicator.Margin = new Thickness(2, offset, 0, 0);
        }
        else
        {
            DropIndicator.Width = 40;
            DropIndicator.Height = 4;
            DropIndicator.HorizontalAlignment = HorizontalAlignment.Left;
            DropIndicator.VerticalAlignment = VerticalAlignment.Top;
            DropIndicator.Margin = new Thickness(offset, 2, 0, 0);
        }
        DropIndicator.Visibility = Visibility.Visible;
    }

    #endregion

    #region 卡片缩略图

    /// <summary>从外部更新卡片缩略图列表</summary>
    public void UpdateCardThumbnails(IEnumerable<(string id, string name, string type, ImageSource? icon, bool visible, bool hidden)> cards)
    {
        CardThumbnails.Clear();
        foreach (var (id, name, type, icon, visible, hidden) in cards)
        {
            var vm = new CardThumbnailViewModel(id, name, type, visible) { IconSource = icon, IsHidden = hidden };
            CardThumbnails.Add(vm);
        }

        // 刷新缩略图区域可见性
        CardThumbnailSection.Visibility = CardThumbnails.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnCardThumbnailClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.DataContext is CardThumbnailViewModel vm)
        {
            CardThumbnailClicked?.Invoke(vm.CardId);
        }
    }

    #endregion

    #region 卡片缩略图拖出

    private Point _thumbDragStartPoint;
    private bool _thumbIsDragging;
    /// <summary>标记拖放是否在侧边栏内部完成（避免误触发拖出事件）</summary>
    private bool _thumbInternalDrop;

    private void OnThumbMouseDown(object sender, MouseButtonEventArgs e)
    {
        _thumbDragStartPoint = e.GetPosition(CardThumbnailList);
        _thumbIsDragging = false;
    }

    private void OnThumbMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed)
            return;

        var pos = e.GetPosition(CardThumbnailList);
        if (_thumbIsDragging ||
            (Math.Abs(pos.X - _thumbDragStartPoint.X) < 5 && Math.Abs(pos.Y - _thumbDragStartPoint.Y) < 5))
            return;

        // 找到被拖拽的卡片
        var element = CardThumbnailList.InputHitTest(_thumbDragStartPoint) as DependencyObject;
        CardThumbnailViewModel? dragVm = null;
        while (element != null && element != CardThumbnailList)
        {
            if (element is ContentPresenter presenter && presenter.Content is CardThumbnailViewModel vm)
            {
                dragVm = vm;
                break;
            }
            element = VisualTreeHelper.GetParent(element);
        }

        if (dragVm == null) return;

        _thumbIsDragging = true;
        _thumbInternalDrop = false; // 重置内部 drop 标记

        var data = new DataObject("CardThumbnail", dragVm.CardId);
        DragDrop.DoDragDrop(CardThumbnailList, data, DragDropEffects.Move);

        // 只在真正离开侧边栏（无内部 target 接受 drop）时才触发拖出事件
        if (!_thumbInternalDrop)
            CardThumbnailDragOut?.Invoke(dragVm.CardId);

        _thumbIsDragging = false;
    }

    /// <summary>卡片缩略图在侧边栏内部放下 → 标记内部 drop，不触发拖出事件</summary>
    private void OnThumbnailInternalDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent("CardThumbnail"))
        {
            _thumbInternalDrop = true;
            e.Handled = true;
        }
    }

    /// <summary>让卡片缩略图所在的列表接受自身格式的拖放，避免 DragLeave 误判</summary>
    private void OnThumbnailPreviewDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent("CardThumbnail"))
        {
            e.Effects = DragDropEffects.Move;
            e.Handled = true;
        }
    }

    #endregion

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}

/// <summary>
/// 侧边栏项目视图模型 — 包含原始 DockItem 和提取的图标。
/// </summary>
public class DockItemViewModel : INotifyPropertyChanged
{
    private readonly DockItem _source;

    public string Name => _source.Name;
    public string TargetPath => _source.TargetPath;
    public string? Hotkey => _source.Hotkey;

    private ImageSource? _iconSource;
    public ImageSource? IconSource
    {
        get => _iconSource;
        set { _iconSource = value; OnPropertyChanged(); }
    }

    public DockItemViewModel(DockItem source)
    {
        _source = source;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}

/// <summary>
/// 卡片缩略图视图模型 — 在侧边栏显示卡片状态。
/// 带卡片边框视觉效果，区别于普通软件图标。
/// </summary>
public class CardThumbnailViewModel : INotifyPropertyChanged
{
    public string CardId { get; }
    public string CardName { get; set; }
    public string CardType { get; }
    public string TypeIcon => CardType switch { "target" => "📂", "temp" => "📋", _ => "📦" };
    public string TypeLabel => CardType switch { "target" => "目标", "temp" => "临时", _ => "映射" };

    /// <summary>卡片边框颜色（强调色系）</summary>
    public string BorderColorHex => CardType switch
    {
        "target" => "#2563EB",
        "temp" => "#0F766E",
        _ => "#4F46E5",
    };

    public string BorderAccentHex => CardType switch
    {
        "target" => "#1D4ED8",
        "temp" => "#115E59",
        _ => "#4338CA",
    };

    private ImageSource? _iconSource;
    public ImageSource? IconSource
    {
        get => _iconSource;
        set { _iconSource = value; OnPropertyChanged(); }
    }

    private bool _isVisible;
    public bool IsVisible
    {
        get => _isVisible;
        set { _isVisible = value; OnPropertyChanged(); OnPropertyChanged(nameof(VisibleIcon)); OnPropertyChanged(nameof(HiddenOpacity)); }
    }

    private bool _isHidden;
    /// <summary>是否收纳在侧边栏中（桌面不可见）</summary>
    public bool IsHidden
    {
        get => _isHidden;
        set { _isHidden = value; OnPropertyChanged(); OnPropertyChanged(nameof(HiddenOpacity)); }
    }

    public string VisibleIcon => _isVisible ? "👁" : "👁‍🗨";

    /// <summary>隐藏时透明度降低，表示暂存状态</summary>
    public double HiddenOpacity => _isHidden ? 0.45 : 1.0;

    /// <summary>工具提示：显示卡片名 + 收纳状态</summary>
    public string ToolTipText => _isHidden
        ? $"{CardName} (已收纳 - 拖出恢复)"
        : $"{CardName} (点击收纳到侧边栏)";

    public CardThumbnailViewModel(string cardId, string cardName, string cardType, bool isVisible)
    {
        CardId = cardId;
        CardName = cardName;
        CardType = cardType;
        _isVisible = isVisible;
        _isHidden = !isVisible; // 不可见 = 收纳在侧边栏
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
