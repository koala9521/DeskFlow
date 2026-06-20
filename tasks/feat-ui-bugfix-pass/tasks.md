# 任务：UI 缺陷修复收口

## 涉及文件
- `src/DeskFlow/Controls/DockBar.xaml`
- `src/DeskFlow/Controls/DockBar.xaml.cs`
- `src/DeskFlow/Controls/SettingsPanel.xaml`
- `src/DeskFlow/Controls/SettingsPanel.xaml.cs`
- `src/DeskFlow/Controls/TextInputDialog.xaml`
- `src/DeskFlow/Features/Common/ThemeManager.cs`
- `src/DeskFlow/Features/Common/WindowInterop.cs`
- `src/DeskFlow/Styles/LiquidGlass.xaml`

## 执行记录

### 1. 侧边栏定位与动画
- [x] 改为优先依据当前窗口所在屏幕重新定位，不再跟着鼠标屏幕跑。
- [x] 调整自动收起定时器与展开/收起动画参数。
- [x] 处理右侧和底部收起时的位置联动，避免边缘错位。

### 2. 强调色与主题
- [x] 重写主题资源应用逻辑，改为更新现有笔刷而不是只替换资源引用。
- [x] 为窗口表面、面板层和弱强调层补齐资源。
- [x] 让设置面板、侧边栏、输入弹窗接入新的主题资源。

### 3. 删除操作与设置同步
- [x] 重写 `SettingsPanel.xaml.cs`，清理旧编码残留和不稳定事件绑定。
- [x] 删除卡片后立即刷新 UI、保存配置并回推主窗口。
- [x] 删除侧边栏快捷方式后立即刷新 UI、保存配置并回推主窗口。
- [x] 快捷键修改与清空改为即时生效。

### 4. 验证
- [x] `dotnet build DeskFlow.sln`
- [x] `dotnet test DeskFlow.sln --no-build`

## 结果
- 当前代码已恢复到可稳定构建、可测试的状态。
- 本轮修复优先把交互链路打通，并把主题/强调色做成真正能落到界面的实现。
