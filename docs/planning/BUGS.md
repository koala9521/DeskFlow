# BUGS

程序行为不符合预期的问题。

## 规则

- Bug = 程序违反了它应该遵守的约定（功能不对、崩溃、UI错乱）
- 技术债务请写到 TECH-DEBT.md

| 优先级 | 含义 |
|--------|------|
| 🔴 高 | 阻塞功能使用 |
| 🟡 中 | 影响体验但有变通方法 |
| 🟢 低 | 视觉小问题/不影响功能 |

## 已修复

| 日期 | 优先级 | 描述 | 文件 |
|:----|:-----:|:-----|:-----|
| 2026-06-04 | 🟡 中 | 测试中默认主题为"liquid-dark"与代码实际默认"liquid-glass"不一致 | ConfigTests.cs |
| 2026-06-04 | 🔴 高 | AddFileItem 中使用 .Result 阻塞 UI 线程，存在死锁风险 | FloatingCard.xaml.cs |
| 2026-06-04 | 🟢 低 | 默认工具 calc.exe/notepad.exe 不带完整路径，图标提取失败 | DeskFlowConfig.cs |
| 2026-06-04 | 🟢 低 | 临时文件卡自定义路径被删除后静默切回默认，未重建 | FloatingCard.xaml.cs |
