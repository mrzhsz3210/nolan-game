# 《道阻且长》 · Nolan

一款面向 Windows PC 的本地单机游戏。这里维护程序、工程规范和可复现的构建检查。世界观原稿与本机策划案另行保管。

**当前里程碑为工程初始化。** 两个入口分别从控制台和 Godot 空场景加载同一组 C# 程序集。模拟规则、可玩内容、存读档、正式界面和内容编辑器都尚未实现。

## 先运行哪一部分

| 目的 | 入口 | 所需环境 |
|---|---|---|
| 只开发和检查独立程序 | [Nolan.slnx](Nolan.slnx) | .NET 10 SDK |
| 打开引擎工程 | [game/project.godot](game/project.godot) | Godot 4.8 .NET、.NET 10 SDK |
| 用 IDE 调试引擎端 C# | [game/Nolan.Game.sln](game/Nolan.Game.sln) | 同上 |
| 自动检查及 Windows x64 导出 | [tools/Verify.ps1](tools/Verify.ps1) | 前两项环境、Windows、匹配的 .NET 导出模板 |

从仓库根目录执行下列两条命令即可检查独立程序。控制台应当依次报告三个程序集已加载，最后输出 `NOLAN_CONSOLE_OK`。

```sh
dotnet build Nolan.slnx -c Release
dotnet run --project src/Nolan.Console -c Release --no-build
```

需要验证完整链路时，按[构建与验证](docs/构建与验证.md)配置编辑器路径，然后运行 `./tools/Verify.ps1 -Export`。构建产物和诊断日志留在本地。

## 从哪里读起

- [协作规范](AGENTS.md)说明决策、模块分工、改动范围与交接方法。
- [技术架构](docs/技术架构.md)说明规则、存储和界面怎样协作，以及不用引擎如何验证机制。
- [时间与存档](docs/时间与存档.md)说明两种推进方式、月初自动存档、精确手动存档及待决边界。
- [内容包](content/README.md)说明程序和内容数据怎样分工，后续编辑器与模组共用哪些约定。

开发顺序以独立模拟、控制台和自动化测试为先。关键操作尽早用简易界面验证，正式美术后置。当前只推进正篇。
