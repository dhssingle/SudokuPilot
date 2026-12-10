# Windows x64 开发和真机环境核验

核验日期为 2026-12-10。对应 [MVP 任务 T01](../tasks/mvp/tasks.md#phase-0--环境与真机可行性)。

| 检查项 | 结果 |
| --- | --- |
| 操作系统 | Windows x64，内部版本 10.0.26200 |
| .NET | `dotnet --list-sdks` 确认 10.0.401 可用，`dotnet --list-runtimes` 确认 .NET 和 Windows Desktop Runtime 10.0.12 已安装。 |
| 游戏 | `Get-AppxPackage` 确认 `Microsoft.MicrosoftSudoku` 2.13.10222.0 已安装，`Get-StartApps` 确认有 Microsoft Sudoku 启动入口。 |
| 首轮采样 | 使用数字主题，记录实际窗口尺寸和 DPI。普通局、每日挑战及捕获和输入闭环由 T02、T03 实测。 |

受限 shell 的 `dotnet --info` 在枚举 Windows 服务时报告访问被拒，但列出了 SDK 与运行时，随后用列表命令独立核实。游戏包和启动入口经只读的桌面账号查询核实。
