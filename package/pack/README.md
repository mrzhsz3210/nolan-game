# Nolan.EmpireEconomy

《道阻且长》全国经济研究引擎的离线教学包。目标框架为 `net10.0`。包中有 `EmpireEconomy.dll` 和它引用的 `Nolan.Core.dll`。使用本包的项目请避免同时引用另一份同名核心程序集。

从 [Windows 年鉴与 .NET 实践包](https://github.com/mrzhsz3210/nolan-game/releases/tag/empire-economy-preview-20261230) 下载实践压缩包。完整解压，在含有 `Nolan.Practice.csproj` 的目录执行 `dotnet run -c Release -- magic`。无需从公共包源安装本包。

## 读出开局第一个月

```csharp
using System;
using System.Linq;
using Nolan.EmpireEconomy;

var engine = new NationalEngine(Presets.All["base"]);
var month = engine.Advance(1);
var employed = month.Cities.SelectMany(t => t.Firms).Sum(f => f.Jobs);
Console.WriteLine($"{month.Year} 年 {month.Calendar} 月，{employed} 人在岗");
```

期号为 1 至 240。第 1 期是 1028 年 1 月。每次用 `Advance` 只前进一个月，`Snapshot` 返回查阅用的副本。重复或跳期会抛出异常。只恢复同版本程序自身生成的研究存档。政策参数、产量和价格用于游戏数值验证。

[四个可执行示例](https://github.com/mrzhsz3210/nolan-game/tree/empire-economy-preview-20261230/package) · [模拟说明](https://github.com/mrzhsz3210/nolan-game/tree/empire-economy-preview-20261230/experiments/EmpireEconomy)
