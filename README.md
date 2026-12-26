# 《道阻且长》 · Nolan

一款面向 Windows PC 的本地单机游戏。这里维护程序、工程规范和构建检查，并保存经作者批准的游戏策划与文案技能副本。世界观原稿和本机工作稿另行保管。

## 2026 年 12 月 26 日 · 正篇策划进度

- 从[游戏设计总纲](docs/游戏策划/00-游戏设计总纲.md)进入人物篇章、国策、议会与地方政治等专题。内含结局。各页区分已定规则、试稿、算例和未定问题。
- [本轮进度](docs/游戏策划/15-政治资源与皇帝压力.md)到政治资源与皇帝压力。[下一轮讨论](docs/游戏策划/00-游戏设计总纲.md#下一轮先谈什么)从国家精神、城市特质和人物状态开始。
- [中文文案技能与批改手册](docs/游戏策划/剧情文案/README.md)保留第一轮研究和校样，等待作者批改。也可直接读 [SKILL.md](skills/tno-narrative-zh/SKILL.md) 或下载[技能原包](skills/tno-narrative-zh.zip)。

## 程序进度

**当前可在控制台验证独立模拟核心。** 分钟事件队列与叙事选择已联动，支持角色材料查询和内存快照恢复。议会名册与出席门槛可独立检查。Godot 仍是加载程序集的空场景。尚无磁盘存读档、正式内容或可玩界面。

## 先运行哪一部分

| 目的 | 入口 | 所需环境 |
|---|---|---|
| 只开发和检查独立程序 | [Nolan.slnx](Nolan.slnx) | .NET 10 SDK |
| 打开引擎工程 | [game/project.godot](game/project.godot) | Godot 4.8 .NET、.NET 10 SDK |
| 用 IDE 调试引擎端 C# | [game/Nolan.Game.sln](game/Nolan.Game.sln) | 同上 |
| 自动检查及 Windows x64 导出 | [tools/Verify.ps1](tools/Verify.ps1) | 前两项环境、Windows、匹配的 .NET 导出模板 |

从仓库根目录构建。无参运行检查三个程序集并输出 `NOLAN_CONSOLE_OK`，加 `--demo` 运行非交互式中文演示。

```sh
dotnet build Nolan.slnx -c Release
dotnet run --project src/Nolan.Console -c Release --no-build
dotnet run --project src/Nolan.Console -c Release --no-build -- --demo
```

演示使用合成数据。外地报贩不在印刷所，玩家代夜班编辑决定印数。调试输出可比较两条分支，报贩收件后只看到《发货单》。最后单独核对议会出席人数。

Windows 下运行 `./tools/Verify.ps1 -CoreOnly` 可一次完成构建、加载检查和四套测试。需要验证完整链路时，按[构建与验证](docs/构建与验证.md)配置编辑器路径，然后运行 `./tools/Verify.ps1 -Export`。构建产物和诊断日志留在本地。

## 从哪里读起

- [协作规范](AGENTS.md)说明决策、模块分工、改动范围与交接方法。
- [技术架构](docs/技术架构.md)说明规则、存储和界面怎样协作，以及不用引擎如何验证机制。
- [时间与存档](docs/时间与存档.md)说明两种推进方式、月初自动存档、精确手动存档及待决边界。
- [内容包](content/README.md)说明程序和内容数据怎样分工，后续编辑器与模组共用哪些约定。

开发顺序以独立模拟、控制台和自动化测试为先。关键操作尽早用简易界面验证，正式美术后置。当前只推进正篇。
