# 一座工场的十八个月

> 铎林接到一批大订单。提高施术强度以后，第一月多产了货。把十八个月的账合在一起，工场能比平常多生产多少？

这套 .NET 10 练习使用《道阻且长》统计年鉴的实际经济引擎。你会用同一份开局做两次独立推演，比较施法与银行政策，保存途中状态，再从付款记录重建账户余额。

[下载本版实践包](https://github.com/mrzhsz3210/nolan-game/releases/download/empire-economy-preview-20261230/Nolan-Economy-Practice-net10-20261230.zip) · [引擎源码](https://github.com/mrzhsz3210/nolan-game/tree/empire-economy-preview-20261230/experiments/EmpireEconomy)

## 先把程序跑起来

需要 .NET 10 **SDK**。不用安装 Godot、Python、Node.js 或第三方包管理器。先用 `dotnet --version` 核对版本。

**从 ZIP 开始。** 完整解压，在能看见 `Nolan.Practice.csproj` 的可写目录打开终端。保留 `feed` 和 `NuGet.Config`。运行下面两行，第一行会自动从随包的本地源还原依赖。

~~~sh
dotnet run -c Release -- magic
dotnet run -c Release
~~~

**从源码仓库开始。** 在仓库根目录运行 `dotnet run --project package -c Release`，或进入 `package` 再使用上面的命令。仓库版引用本地引擎项目，方便从练习单步调试到生产、家庭和贷款模块。只复制仓库里的 `package` 文件夹会缺少经济引擎，请使用完整克隆或发布页的离线 ZIP。

## 四个实验

以下命令都在实践项目目录执行。示例数字来自种子 1028，金额以洛朗计，实际增加值按基期价格计。研究参数不会写入游戏。

| 打开源文件 | 先运行 | 自己换一个条件 |
|---|---|---|
| [01 · 工场赶单](Labs/Magic.cs) | `dotnet run -c Release -- magic` | 把乙局强度换为 `magic 1.00`，检查两局是否重合 |
| [02 · 旧债与新贷](Labs/Bank.cs) | `dotnet run -c Release -- bank 250` | 改成 `bank -150`，看哪笔钱先变 |
| [03 · 途中存档](Labs/Checkpoint.cs) | `dotnet run -c Release -- save 55` | 改成 `save 240`，把后续复核延长至二十年末 |
| [04 · 漏掉的转账](Labs/Ledger.cs) | `dotnet run -c Release -- ledger 120` | 改成 `ledger 1`，比较错在哪两个账户 |

### 01　只改一个条件

在 [Magic.cs](Labs/Magic.cs) 找到 `orders with { Labor = intensity }`。两局的订单条件都来自 `orders`，乙局只调施术强度。先看第 37、38 期的下工心力和增加值，再看第 54 期结束时的合计。默认强度 1.45 时，甲局合计 9,802,352.28，乙局合计 9,064,189.22。试着在 0.75 至 1.50 之间找一个比默认方案更好的选择。比较时保留同一套订单和种子。

### 02　把月度流量与存量分开

政策年率基准为 3%。100 基点等于 1 个百分点。第 37 期调整 250 个基点后，甲乙的年率分别为 3% 和 5.5%。当月旧约实收利息同为 5,719.46，实际新放款已经不同。下一期再读 `BankInterest`。第 55 期恢复日常报价后，还在履行的合同继续按原约定结算。可输入的范围是 −200 到 500 基点。

### 03　能否从同一个月继续

第 40 期铎林机械业仍有 66 人在训。程序将该期完整状态写入输出目录里的 `practice-saves`，用新文件名避免覆盖上一次练习。用 `Resume` 读回，每次前进一步，按顺序核对收付、国内交货、境外入料和最后的完整存档。试着注释掉清空查阅副本的那一行，结果应该相同。练习存档只供相同版本的引擎读取。

### 04　总额对了，账户就对了吗

程序用月初余额和转账记录自己算一遍月末账。第二遍用 `SkipLast(1)` 在副本中漏掉最后一笔。第 120 期，共复核 10,643 笔。家庭携款记录少了一笔 972.99，两个账户的误差方向相反，全国总额仍然一致。试着先在纸上写出哪个账户偏多，再看程序输出。

## 复核、还原和再利用

- `dotnet run -c Release -- --check` 依次跑四项，存档复核延长到第 240 个月。成功输出 `PASS` 并返回 0。无效参数返回 2，复核失败返回 1。用 `--help` 替换 `--check` 可查看范围。
- ZIP 的 `feed/` 内只有 `Nolan.EmpireEconomy` 版本 `1.0.0-preview.20261230.1`。它同时提供 `EmpireEconomy.dll` 与 `Nolan.Core.dll`。本项目的包版本已锁定，离线缓存写在项目自己的 `obj` 下。不会修改用户级包源，也不用登录 GitHub Packages。包内的 `SHA256SUMS.txt` 可逐文件核验。
- 若要把引擎用于新的 `net10.0` 控制台项目，在该项目里运行 `dotnet add package Nolan.EmpireEconomy --version 1.0.0-preview.20261230.1 --source "<解压后的 feed 目录>"`。在 C# 中引用 `Nolan.EmpireEconomy`。使用本地包时不要再加同名程序集的项目引用。
- 若要从仓库重新打包，在仓库根目录使用 PowerShell 7 运行 `./package/Pack.ps1 -Check`。脚本会创建独立输出目录，从压缩包重新解压，以空缓存和唯一的本地包源复跑。打包工程与 [包内 README](https://github.com/mrzhsz3210/nolan-game/tree/empire-economy-preview-20261230/package/pack) 一起维护。
- 想继续读代码，可以从 [Program.cs](Program.cs) 进入四份练习。模拟的二十年按月运行，1 为 1028 年 1 月，240 为 1047 年 12 月。输入无效时建议先核对期号和单位。
