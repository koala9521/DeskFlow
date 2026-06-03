# Changelog

格式基于 [Keep a Changelog](https://keepachangelog.com/)，
版本号遵循 [语义化版本](https://semver.org/)。

## [Unreleased]

### 重构
- 按 Feature 模式重组项目结构
- 提取 CardManager、DesktopOrganizer、DebugLogger
- 简化 MainWindow（420 行 → 200 行）
- 添加 .editorconfig 统一代码风格
- 添加 DeskFlow.Tests 测试项目（20 个单元测试）

## [0.1.0] - 2026-06-01

### 新增
- 浮动卡片：映射收纳盒和目标收纳盒
- 侧边栏 DockBar：可停靠四边，快速启动程序
- 系统托盘：右键菜单管理所有操作
- 毛玻璃效果：Mica / Acrylic 自适应
- 卡片拖拽、缩放、折叠
- 文件同步：目标收纳盒绑定目录双向同步
- 桌面整理：按文件类型自动归档
- 设置面板：卡片管理、侧边栏配置、外观设置
