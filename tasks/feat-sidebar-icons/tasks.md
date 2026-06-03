# 任务步骤：侧边栏真实图标 + 边缘贴合

## 要改的文件

- `src/DeskFlow/Features/Common/IconExtractor.cs` — **新建**：从 .exe/.lnk 提取图标
- `src/DeskFlow/Controls/DockBar.xaml` — 重写布局，边缘贴合
- `src/DeskFlow/Controls/DockBar.xaml.cs` — 重构渲染逻辑，使用真实图标
- `src/DeskFlow/Features/Settings/DeskFlowConfig.cs` — 添加侧边栏宽度配置
- `src/DeskFlow/Controls/SettingsPanel.xaml` — 添加宽度设置

## 执行步骤

### 第1步：创建图标提取工具

- [ ] 创建 IconExtractor 类，使用 Windows API 从 .exe/.lnk 提取图标
- [ ] 支持提取为 ImageSource，可直接绑定到 WPF Image 控件
- [ ] 处理文件不存在、无图标的边界情况

**验证：** 对 calc.exe、notepad.exe 等测试提取，能拿到真实图标

### 第2步：DockBar 布局改为边缘贴合

- [ ] 重写 DockBar.xaml：去掉 Border 圆角和内边距，改为全屏贴合
- [ ] DockBar.xaml.cs：获取屏幕实际工作区尺寸，设置窗口位置和大小
- [ ] 左边缘：Left=0, Top=0, Width=可配置, Height=屏幕高度
- [ ] 右边缘：Left=屏幕宽-宽度, Top=0, Height=屏幕高度
- [ ] 保留自动隐藏功能
- [ ] 添加宽度设置（窄：48px / 宽：64px）

**验证：** 侧边栏从左/右边缘无缝贴合，无缝隙无错位

### 第3步：图标渲染到侧边栏

- [ ] DockBar 加载时，对每个 DockItem 调用 IconExtractor 获取图标
- [ ] 用 Image 控件替换 TextBlock 显示图标
- [ ] 图标显示为 32x32 或 48x48，保持清晰
- [ ] 如果提取失败，显示默认图标 fallback

**验证：** 侧边栏显示软件真实图标，而非 emoji

### 第4步：完整验证

- [ ] 左边缘贴合正常
- [ ] 右边缘贴合正常
- [ ] 图标提取正常显示
- [ ] 自动隐藏功能正常
- [ ] 控制面板修改侧边栏设置生效
- [ ] 现有卡片和控制面板不受影响

**验证：** `dotnet build` 无错误，全部功能可操作

## 完成检查

- [ ] 完成标准全部打勾
- [ ] 没有引入新 bug
