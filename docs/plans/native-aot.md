# SudokuPilot Windows x64 Native AOT 实施计划

基于 [项目规划](../SudokuPilot.md) 和 [批量游玩验收记录](../testing/2026-12-10-batch-gameplay-acceptance.md)，为现有 .NET 10 CLI 增加 Windows x64 Native AOT 发布方式。实施顺序和逐项验收条件见 [任务清单](../tasks/native-aot/tasks.md)。

## 现状与交付目标

2026 年 12 月 12 日在本机用 `PublishAot=true` 试发 `win-x64`。发布生成了 EXE，`--help` 返回 0。发布日志包含 `IL2026` 和 `IL3050`。运行 `solve` 与 `recognize` 均因默认 JSON 反射序列化被禁用而失败。原始日志位于本机 `artifacts/native-aot-check-20261212-180259/`。

- 交付可在未安装 .NET 运行时的 Windows x64 环境中启动并执行命令的 Native AOT 发布版。
- 现有依赖框架的发布方式继续可用。两种发布版沿用相同的 CLI 参数、退出码、JSON 输入输出和安全停止规则。
- 验证离线求解与盘面识别、真机截图与 OCR、Classic 和 Irregular 普通局批次，以及三种每日挑战。

## 实现范围

### JSON 源生成

盘点以下入口和资源的 JSON 类型。优先复用现有命名类型，将匿名报告替换为源码生成可见的命名类型，通过 `JsonSerializerContext` 或生成的 `JsonTypeInfo` 读写。枚举保留当前 camelCase 字符串表示。保留现有 JSON 字段名、空值和错误路径，特别是棋盘中的确认空白 `0` 与未知值 `null`。[System.Text.Json 源生成](https://learn.microsoft.com/en-us/dotnet/standard/serialization/system-text-json/source-generation)

| 入口或资源 | 适配内容 |
| --- | --- |
| `solve` | 读取带或不带 `regions` 的棋盘文件，输出求解状态与建议。 |
| `capture`、`recognize` | 截图和单元格坐标、盘面与 HUD 报告、已结束画面和人工修正文件。 |
| `run`、`play`、`daily` | Dry-run、成功与安全停止的结构化结果，包括输入计数、逐局结果及未扫描日期。 |
| `Recognition/digits.json` | 通过生成的元数据加载内嵌数字模板，以原有真实棋盘样本验证分类与回读。 |

在适配后增加关闭默认 JSON 反射的验证。比较依赖框架版与 AOT 版的 JSON 字段、枚举值、空值和退出码。耗时等随运行变化的字段单独核对类型与取值范围。

### Windows x64 发布与依赖验证

核对 .NET 10 SDK、Visual Studio 的 C++ 桌面开发工具和 Windows SDK。用独立发布目录保留两种构建，用发布日志定位裁剪和 AOT 警告。逐项验证 `System.Drawing` 的读取、截图和写图，Windows OCR 的 WinRT 调用、Win32 窗口检查，以及日志和中断控制。依据编译诊断和实测结果调整受影响的依赖或调用。发布方式参考 [Microsoft .NET Native AOT 部署说明](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/?tabs=windows)。

从仓库根目录执行拟采用的发布命令。

```powershell
dotnet publish src/SudokuPilot/SudokuPilot.csproj -c Release -r win-x64 -p:PublishAot=true -o artifacts/publish/win-x64-aot
.\artifacts\publish\win-x64-aot\SudokuPilot.exe --help
```

验收时核对可执行文件的 x64 架构和 SHA-256，在未安装 .NET 运行时的 Windows x64 环境运行帮助、离线求解与识别样本。供真机测试的发布产物使用同一份构建。

## 验证矩阵

| 场景 | 通过条件 |
| --- | --- |
| Release 构建与离线回归 | `dotnet build`、`dotnet test` 通过。AOT 发布成功，项目代码无未解决的裁剪或 AOT 警告。 |
| 发布版 CLI 冒烟 | `--help`、离线 `solve`、`capture --input`、`recognize --input` 和离线 `run --dry-run --input` 正常。校验人工修正、无效输入、错误报告与退出码。结果与依赖框架版相符。 |
| 真机截图与 OCR | 从发布版 CLI 捕获真实棋盘并读出模式、难度与挑战状态。确认棋盘定位、截图写入和一次安全填数回读；Dry-run 全程零输入。 |
| 普通局批次 | 使用默认超时，Classic Grandmaster 和 Irregular Grandmaster 各从主菜单连续确认 10 局胜利，达到目标局数后停止。输入尝试均通过回读，结果页误填计数为 0。 |
| 每日挑战 | 使用 `daily --all-unfinished` 覆盖当月可访问的待办，确认 Classic、Irregular 和 Ice Breaker 各有实际通关并在日历复核，完成报告中的未扫描日期为 0。复跑跳过已有成果，已确认全部完成时返回零新增输入。 |
| 安全停止 | 真机核对失焦和 Esc 停止，记录停止原因，确认停止后无新增输入。 |

真机直接运行发布版 CLI，沿用英文界面、数字主题和 Windows 英语（美国）OCR。记录游戏版本、客户区尺寸、DPI、关卡、输入回读、误填及安全停止证据。缺少可访问的任一类型挑战时，记录已验证范围，待该类型可玩后补验。

## 实施阶段与风险

| 阶段 | 任务 | 风险与处理 |
| --- | --- | --- |
| 发布基线与接口 | A01–A02 | 匿名类型、枚举转换和嵌套报告可能依赖反射。先保存代表性输入输出，再迁移到源生成并做契约对照。 |
| 原生发布与冒烟 | A03–A04 | 编译通过后仍可能在图像或 WinRT 路径失败。分别用完整游戏截图、离线输入和真机只读捕获触发对应路径。 |
| 真机验收与交付 | A05–A06 | 失焦、游戏更新及每日挑战可玩性可能影响覆盖。保留各次执行记录，用稳定的 Windows 交互会话完成验收。 |

全部任务达到验收条件后，在 README 补充发布与运行方式，并将真机结果和证据路径记入 `docs/testing/`。
