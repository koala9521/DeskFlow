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

- [ ] DeskFlowConfig.cs 中 Theme 枚举增加：Black, White, Transparent, Acrylic, Mica, LiquidGlass
- [ ] SettingsPanel 添加 6 个主题单选按钮
- [ ] 每个主题对应不同的 WindowInterop 效果
   - Black/White → 纯色背景
   - Transparent → 透明度
   - Acrylic → EnableWin10Acrylic
   - Mica → EnableMica
   - LiquidGlass → 保留现有的液态玻璃样式
- [ ] 主题切换后通过事件通知 MainWindow 更新所有窗口

**验证：** 切换到每个主题都能看到正确效果

### 第3步：控制面板功能对接

- [ ] 卡片列表显示/删除功能保持正常
- [ ] 侧边栏位置选择（左/右/上）
- [ ] 侧边栏项目增删
- [ ] 保存按钮生效

**验证：** 所有操作都保存到 config.json，重启后不变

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
