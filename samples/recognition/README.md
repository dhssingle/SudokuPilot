# 真机识别样本

这些样本来自 Microsoft Sudoku 2.13.10222.0，采集时为数字主题、120 DPI。棋盘与单元格的预期状态标注在 `RecognitionTests.cs`，日历日期和挑战卡片的预期状态标注在 `ChallengeCalendarTests.cs`。

| 文件 | 场景 |
| --- | --- |
| `classic-windowed.png` | 窗口状态下的 Classic Easy 初始棋盘。内置模板来自此棋盘中每个数字的一处已知格。 |
| `classic-maximized.png` | 同一棋盘最大化，R1C1 已填入蓝色的 `9`，包含选中和同值高亮。 |
| `ice-initial.png` | 2026-12-10 Ice Breaker Easy 每日挑战，六个冰块为未知格。 |
| `ice-after-one-move.png` | 同一挑战在 R1C2 填入 `6` 后，五个冰块留在棋盘。 |
| `ice-medium.png` | 2026-12-09 Ice Breaker Medium 每日挑战初始盘面，目标为 11 步内清除七块冰。SudokuPilot 实际使用六步通关。 |
| `irregular-daily.png` | 2026-12-10 Irregular Medium 每日挑战，目标为完成三行。没有预置区域模板，测试用标注核对逐格归属。 |
| `irregular-after-two-rows.png` | 同一挑战在自动填完两行后，进度为 `2/3 rows`、失误为 `0/3`。R3C2 的蓝色数字 `3` 补充识别模板，用于回归先前的低置信度停止。 |
| `irregular-ordinary.png` | Irregular Easy 普通局初始棋盘，区域布局与每日挑战不同，测试逐格核对边界生成的区域映射。 |
| `irregular-blue-four.png` | 同一普通局中 R8C8 的蓝色 `4`。此格用于回归彩色区域边缘旁的玩家填数回读。 |
| `irregular-grandmaster-blank.png` | 2026-12-12 Irregular Grandmaster 最大化批次第 2 局的 R1C3。底部蓝色区域阴影曾被识别为候选笔记，预期状态为空白。 |
| `calendar-date-2026-03-10.png`、`calendar-date-2026-04-01.png`、`calendar-date-2026-05-01.png`、`calendar-date-2026-07-01.png`、`calendar-date-2026-07-05.png`、`calendar-date-2026-07-06.png` | 历史每日挑战的日期详情页，客户区 2560×1389。全屏 OCR 曾漏读日期标签，局部增强后应确认对应日期与三张待办卡片，并拒绝相邻日期。样本遮盖了右上角的账号信息。 |
