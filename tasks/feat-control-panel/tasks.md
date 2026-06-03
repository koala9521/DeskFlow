# 任务步骤：控制面板重构

## 要改的文件

- `src/DeskFlow/Controls/SettingsPanel.xaml` — 重写布局，支持拖拽和缩放
- `src/DeskFlow/Controls/SettingsPanel.xaml.cs` — 重构交互逻辑
- `src/DeskFlow/Features/Settings/DeskFlowConfig.cs` — 扩展主题配置
- `src/DeskFlow/Features/Common/WindowInterop.cs` — 主题效果应用
- `src/DeskFlow/MainWindow.xaml.cs` — 适配新主题系统

## 执行步骤

### 第1步：窗口改为可拖拽 + 可缩放

- [x] 修改 XAML：MinWidth/MinHeight，ResizeMode=CanResizeWithGrip
- [x] 实现标题栏拖拽（MouseLeftButtonDown + DragMove）
- [x] 添加原生 ResizeGrip 缩放把手
- [x] 保留最小化/关闭按钮

**验证：** ✅ 编译通过，测试通过。控制面板可拖拽移动、右下角可缩放

### 第2步：扩展主题系统

- [x] DeskFlowConfig.cs 中添加 AppTheme 枚举（6种主题）
- [x] SettingsPanel 添加 6 个主题单选按钮（3×2 网格）
- [x] 主题选择保存到配置
- [x] 主题切换后通过 ThemeManager 应用到所有窗口
   - ThemeManager: 统一管理6种主题的背景/效果
   - FloatingCard: OnLoaded 时应用主题
   - DockBar: OnLoaded 时应用主题
   - SettingsPanel: 打开和保存时应用主题
   - WindowInterop: 添加 DisableBackdrop 方法

**验证：** ✅ 6种主题可切换并实际改变窗口外观

### 第3步：控制面板功能对接

- [x] 卡片列表显示正常
- [x] 新增卡片（映射/目标）正常
- [x] 删除卡片（确认后删除）正常
- [x] 重命名卡片（新增 ✎ 按钮 + TextInputDialog）
- [x] 侧边栏位置选择（左/右/上/底）正常
- [x] 侧边栏项目增删正常
- [x] 保存按钮生效
- [x] 修复事件泄漏：CardList/DockList 取消订阅前一个 handler

**验证：** 所有操作保存到 config.json，重启后不变

### 第4步：完整验证

- [ ] 拖拽控制面板 → 正常
- [ ] 缩放控制面板 → 正常
- [ ] 切换所有 6 个主题 → 效果正确
- [ ] 新建/删除卡片 → 卡片列表更新
- [ ] 修改侧边栏 → 侧边栏变化
- [ ] 关闭控制面板再开 → 配置保持
- [ ] 现有的卡片和侧边栏不受影响

**验证：** `dotnet build` 无错误，全部功能可操作

## 完成检查

- [ ] 完成标准全部打勾
- [ ] 没有引入新 bug
- [ ] 代码已提交并打 tag（v0.2.0）
