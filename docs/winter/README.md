# 白榆冬赈　独立试演

[工程首页](../../README.md) · [构建与验证](../构建与验证.md#试玩白榆冬赈) · [正篇策划](../游戏策划/00-游戏设计总纲.md)

Windows x64 导出件默认进入冬赈。需要对照仓场时，给同一份 `Nolan.exe` 传入 `-- --granary`。试演的故事、试算金额、树节点和判据只用于验证相应设计。

## 怎样开始

- 想玩，先读[玩家手册](玩家手册.md)上半部分。试演组丙，开始试演，选奥斯温。其余四人的次序由玩家自己决定。
- 想查策划，读[逐章试验记录](逐章试验记录.md)。表格与游戏里的「同案对照 → 按策划章节查」相互对应。每行注明测试条件和适用范围。游戏内索引覆盖制作时的第 00 至 50 章。第 51 章列出待议局面，后续的[危机接管](../游戏策划/52-重大危机与国策树接管.md)、[倒阁与听证](../游戏策划/53-倒阁危机与铎林听证的衔接.md)及[临时政府的政治斗争](../游戏策划/54-临时政府与伊蕾娜的政治斗争.md)仍在纸面验收。
- 想复验一项因果，按[试演约定](试演约定.md)设定对照，再查[逐日收讫簿](白榆收讫簿.md)。把第 18 份留在右手，再把左手的急递改成先办授信。核对两卷的市库余额、签名和元旦短篇。
- 想看文案，打开[事件与档案数据](../../content/winter/white-elm.json)或查看[插画和生成提示](配图.md)。游戏中的读者所见、经办人所知和可以引用的证据分别判断。

## 按专题查验

| 要复核的内容 | 记录或程序 |
|---|---|
| 资金、工钱、贸易、运输和建设 | [经济对照](经济对照.md) · [工程与科研](工程与科研.md) |
| 出席、表决、立法、选举与提前终局 | [政治对照](政治对照.md) · [公职与选举](公职与选举.md) |
| 登记、补正、核查、宰相和问责 | [行政对照](行政对照.md) · [施政与倒阁](施政与倒阁.md) |
| 听证、交卷、相抵文书和承诺 | [听证程序](听证程序.md) · [交卷危机](交卷危机.md) |
| 城市、政府、对手与跨篇改选 | [二十城争夺](二十城争夺.md) · [声明](二十城声明.md) · [对手与改选](对手与改选.md) |
| 限时答复、反制与交接 | [交涉核心](../../src/Nolan.Core/Winter/WinterNegotiation.cs) · [压力与交接](压力与交接.md) |
| 一件事经过五人手中的过程 | [人物进度](../../src/Nolan.Core/Winter/WinterSession.cs) · [改答与试算](../../src/Nolan.Core/Winter/WinterRehearsal.cs) · [逐日复盘](../../src/Nolan.Core/Winter/WinterReview.cs) · [存档](../../src/Nolan.Persistence/WinterSaves.cs) |
| 排版、输入和原件调阅 | [事件窗](../../game/Winter/WinterStories.cs) · [逐项改答](../../game/Winter/WinterSamples.cs) · [实机脚本](../../tests/Godot/WinterTraversal.cs) |

## 复跑

在仓库根目录，用 PowerShell 7 和[工程规定的工具](../构建与验证.md)执行。制作运行包要先通过完整导出。只运行现成的试玩不需要开发环境。

```powershell
./tools/Verify.ps1 -Export
dotnet run --project tests/Nolan.Winter.Tests -c Release --no-build -- --mix
./tools/TestWinterPackage.ps1 -Width 1920 -Height 1080
./tools/TestWinterPackage.ps1 -Width 1440 -Height 1080
./tools/PackWinter.ps1 -Retake
```

[导出检查](../../tools/Verify.ps1)逐项运行独立测试，并将[试验单](../../tests/Nolan.Winter.Tests/WinterStudy.cs)的结果与现有收讫簿对照。混排使用固定输入生成器，验证每一份试验单的路径、逐日签收与未采用的答复。这里的组合分布不能当作玩家的达成概率。

[图形检查](../../tools/TestWinterPackage.ps1)使用当前机器的显卡与系统字体，窗口在后台运行。按实际可见的按钮坐标输入，检查遮挡、隐藏资料、分页、超界和磁盘读回。运行时的截图与验证进度留在程序目录旁的 `checks` 文件夹。相同窗口宽度复跑会更新同名截图。检查日志另生成文件。缩放和窗口比例会影响总页数与总点击次数。若只校读长文，加 `-ProofOnly`。

[打包脚本](../../tools/PackWinter.ps1)使用核准的导出目录和这份独立试演的四页手册，生成压缩包后解压逐件比对。默认同名文件已存在时保留原件，`-Retake` 在 `artifacts/retakes` 下另开一份。用 `TestWinterPackage.ps1 -Folder` 加上打包脚本给出的解压目录，可再验一次同名中文目录里的运行程序、章节和手册链接。
