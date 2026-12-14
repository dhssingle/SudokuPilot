# 普通局速度验证

Windows 11 x64 Build 26200，Microsoft Sudoku 2.13.10222.0 英文界面、数字主题、120 DPI。使用 Release 框架依赖版，默认超时。Classic 客户区 1185×1083。Irregular 首局由 1682×1071 调整至 2202×1150，后续使用 2202×1150。

## 计时方法

先从主菜单运行下列命令。确认计划后去掉 `--dry-run`，保留标准错误中的 `Timing (ms)` 和标准输出中的 JSON。更换模式、难度、局数和速度档位即可复测。

```powershell
.\SudokuPilot.exe play --mode classic --difficulty easy --count 50 --speed fast --dry-run
```

每局 `total` 从进入单局填数流程计到确认通关或停止，包含最后一格等待游戏反馈的时间。批次的 `elapsedMilliseconds` 另含开局和局间导航。`selection` 含选格、检查和点击数字，`readback` 含等待、局部预检和完整画面回读。完整回读的帧数与处理耗时单独列出。分项只累计成功走完该阶段的操作，中途停止的局用总耗时统计。

## 结果

| 场景 | 完成局数 | 每局填数流程均值 | 每格均值 |
| --- | ---: | ---: | ---: |
| Classic Easy，原始时序 | 1 | 57.11 秒 | 1.360 秒 |
| Classic Easy，balanced | 1 | 47.11 秒 | 1.095 秒 |
| Classic Easy，fast | 50 | 37.68 秒 | 0.949 秒 |
| Classic Grandmaster，fast | 10 | 46.71 秒 | 0.876 秒 |
| Irregular Grandmaster，fast | 10 | 51.44 秒 | 0.946 秒 |

Classic Easy 的两个对照档各测一局，题目不同，按格对比仅作估计。fast 的 50 局共 1,985 格，两批 CLI 运行时间合计 2,727.82 秒。第 2 局胜利后遇到结算控件识别中断，改为连续两帧确认按钮位置，随后连续完成 48 局。

Classic Grandmaster 首局因计时器文字覆盖原有的标题颜色采样点而停在零输入。修正为多点确认后，原图回放通过。用 `run` 完成原棋盘，再用 `play` 连续完成 9 局，合计 533 次输入均已确认。

Irregular Grandmaster 在 1185×1083 客户区下出现难度文字与计时器重叠，扩大窗口后确认标题。第 1 局 R3C6 的蓝色数字 1 未通过置信度检查，调整窗口后通过预演确认该格和唯一解，再接着填。第 7 局鼠标落点检查失败，选中框干扰区域识别，重新选格并验证区域和唯一解后继续。共 544 次输入，543 次直接回读确认，另 1 次由重新识别确认。统计合并中断前后的运行时间，不计人工排查间隔。验收结束后恢复原窗口位置和大小。

## 验证范围

Release 构建和 76 项测试通过。Windows x64 Native AOT 版通过离线 Irregular 求解预演，输入次数为 0。此次真机测速覆盖普通局，Ice Breaker 和每日挑战使用原始等待策略。逐格回读和胜利确认通过，未逐局保存游戏的 Mistakes 计数。

本地日志和截图位于 `artifacts/speed/`。Classic 对照见 `base.log` 和 `balanced/`，加速批次见 `easy50/`、`easy48/`、`classic-first.log`、`classic9/`。
Irregular 见 `irregular-first.log`、`irregular-resume.log`、`irregular9/`、`irr7.log` 和 `irregular3/`。

## 最小窗口下的连续换题

Microsoft Sudoku 2.13.10222.0，英文数字主题，120 DPI。客户区固定高度 665 像素，宽度 909 时游戏要求调整窗口，910×665 可玩。以下测试均为 Classic Easy，使用 fast 档。

独立测试程序从识别胜利提示计时，直到结果页按钮出现。自然播放用时 10.09 秒，只点一次用时 9.69 秒。每次重新识别并在按钮出现前反复点击胜利提示，两次分别用时 1.65 和 1.17 秒。经主菜单再开局用时 4.76 秒，选择 `Play Again` 用时 2.77、4.25 和 2.81 秒。换题前后首行给定数从 `050076010` 变为 `280003609`，0 表示空格。样本量较小，耗时仅供参考。

鼠标选格后按数字键的输入阶段约 142 毫秒，鼠标点数字约 143 毫秒。键盘试验三次均未独立完成整局，两次观察到选中高亮使其他格的识别置信度下降，回读超时。正式版保留鼠标输入。另有三格空白因网格线进入裁剪区被判为笔记，修复后回放原图通过，增加了边线与真实笔记共存的回归测试。

正式 CLI 执行 `play --mode classic --difficulty easy --count 3 --speed fast`，连续通关 3 局，用时 127.12 秒。逐局确认 40、38、40 格，共 118 次输入，无重试或安全停止，未另行记录 Mistakes。两次通过结果页换题，最后一局未再开局。测试结束后恢复原窗口。未在 Irregular 上复测此次换题改动。

本地探针记录见 `artifacts/speed2/`，正式 CLI 日志、结果及末帧见 `artifacts/speed/replay-mini/`。Release 构建和 79 项测试通过。

## Irregular Grandmaster 开局标题回归

Windows 11、Microsoft Sudoku 2.13.10222.0 英文数字主题，1185×1083 客户区，120 DPI。选择 Irregular Grandmaster 后棋盘已显示，但计时器覆盖了难度名称末尾。启动与棋盘回读均将标题读成 `Irregular Grandmastéime:`，导致原版在填数前等待 45 秒并停止。

使用[真机截图](../../samples/recognition/irregular-grandmaster-overlapping-timer.png)回归。只有识别到 Irregular、Grandmaster 的可见前缀、相邻的计时器及有效时间，才接受这个重叠格式。开局画面另外校验紫色标题栏。请求其他模式、难度或 Daily Challenge 时仍不匹配。

修复后的开局判定通过。对当前棋盘运行 `run --mode irregular --dry-run` 得到唯一解，输入次数为 0。Release 构建和 84 项测试通过。此次验证未启动 50 局批次。

### 1185×1083 连玩验收

沿用上述游戏版本、主题、尺寸和 DPI，通过终端执行下列命令，使用默认速度和超时。

```powershell
.\SudokuPilot.exe play --mode irregular --difficulty grandmaster --count 10
```

首批连续通关 2 局，第 3 局的 `R4C5 = 9` 已写入，图像与单一数字模板的匹配分数略低于阈值。加入同局另一个蓝色 9 的模板，保持识别阈值，用[失败格截图](../../samples/recognition/irregular-blue-nine.png)回归。重新识别后继续完成该局。

第二批连续通关 8 局，第 9 局因未能确认选中空白的 `R8C9` 停止，481 次数字输入均已回读确认。普通 Irregular 局允许在重新确认整盘的数字、格状态与分区一致后重试选格一次。重选后仍须确认选中且为空白，才发送数字。失败的两批和补完局均单独记录。

第三批连续通关 9 局，第 10 局首次选格前后识别结果不一致，在零数字输入时停止。普通 Irregular 开局改为两次识别结果一致后再开始选格。补完第 10 局用 53 次数字输入，均通过回读。

第四批第 5 局剩余的 `R7C3` 被角落的蓝色分区阴影视为候选笔记。加入[角落阴影截图](../../samples/recognition/irregular-corner-shadow.png)回归，验证空白和真实笔记两种情况。修复后只填入 `R7C3 = 6`，确认该局胜利。

最终批次从主菜单连续通关 10/10 局，耗时 816.03 秒，共 553 次数字输入，全部通过回读。没有重选、暂停或安全停止。末局结算页显示 `Mistakes 0` 和 `Hints Used 0`，到达目标后没有额外开局。Release 构建和 87 项测试通过。

最终批次的预演、输入日志、JSON 结果和末局结算截图位于本地 `artifacts/irregular-v013-narrow/`。中断记录分别位于 `artifacts/irregular-v013-acceptance/`、`artifacts/irregular-v013-verified/`、`artifacts/irregular-v013-final/` 和 `artifacts/irregular-v013-release/`。
