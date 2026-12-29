# 白榆市民的一年

《道阻且长》微观经济独立实验。四户人家各自试排十二个月，另有一天工钱的购买力、仓场百户、磨坊与商铺、温特家四组对照。各页互相独立。详见[研究与验收](研究与验收.md)。

## 试玩

打开工作树下的 [WhiteElm.exe](../../artifacts/micro/play/WhiteElm.exe)。程序只监听本机回环地址的随机端口，自动打开默认浏览器。没有自动打开时，把控制台第一行地址复制到浏览器。页面、图形和计算都在本机，无需联网。保持控制台开启，结束时按 Ctrl+C 或关闭该窗口。

- **先过一个冬月。** 选仓场临工，留底对照。二月只有 20 日，试着赊 4，再过到三月看能还多少。换回留底比较。选“起伏的一年”时六月工资延到七月，八月停工，十月缺柴，十一月缺粮。
- **过完全年。** 可以点月份直接重排，或逐月按“过到下个月”。十二月按“查看年结”。改动会从年初按既定选择重新演算，先前月份保持原值。四户各留一份对照。换预设会覆盖当前户的计划，两个互换入口均交换计划、预设与撤回记录。手动调整后的重置沿用该计划的原预设，刷新页面会丢失全部安排。
- **试试另一家。** 装订工一家可预排九月升学或学徒。对菜农和旅店分别选择“新站收运农货”和“新站收货，旧站停客运”。旅店只在后者失去部分客源。繁忙年里留意同一件挂钟会买几次。
- **一洛朗。** 试着买几份早饭，再试带上第二天的工钱。点减班涨价按钮会把仓场临工一月改为独立试题，保留其他月份的输入。家庭页可撤回试题，恢复原先一月，留底不受影响。
- **仓场百户。** 先试“均发 80”和“核实发 80”，再试“先赊后领”，关闭次月实领。比较上月东西买齐与下月欠款结清之间的差别。展开“各户具体缺了什么”检查实物和钱。
- **磨坊与商铺。** 先看原分组，再对比拆户只付现和两种赊购。展开逐柜台检查，向下读十一月分行业的订单系数和临工工资。
- **温特家。** 依次记下愿望、结清委托、核对纸封、用温特私款买缎带、回家、送礼、跨月。下面的幕号只读。重新开始时可以改让没药自己买。

## 从源码复跑

在微观工作树根目录的 PowerShell 运行。使用 Git、PowerShell 5.1 或以上、.NET 10 SDK。先确认当前窗口的 `dotnet --version` 能找到 SDK。本机工程提供的 Nolan 环境也可使用，加载后须回到**微观工作树**。运行成品无需安装 SDK。

```powershell
git rev-parse HEAD
git cat-file -t 297d1db0d067bfd1e45db71b121af19d1d1608d9
powershell -NoProfile -ExecutionPolicy Bypass -File experiments/Micro/Verify.ps1
dotnet run --project experiments/Micro -c Release
```

脚本从本机共享 Git 对象库读取固定宏观提交的 Model 源码，展开到本树忽略目录，检查本树 Nolan.Core 与参照一致，在微观程序集内编译同一份模型。无需启动宏观程序或写入其工作树。仅主线的浅克隆若缺此对象，不能从头编译适配器。直接运行打包程序不依赖 Git 对象库。

```powershell
# Windows x64 自包含包，需对应 .NET 与 ASP.NET 运行时包
powershell -NoProfile -ExecutionPolicy Bypass -File experiments/Micro/Verify.ps1 -Package
# 可选的浏览器验收，包含上述打包并覆盖同名本机实验输出
powershell -NoProfile -ExecutionPolicy Bypass -File experiments/Micro/Verify.ps1 -Browser
# 单独检查完整仓库核心
powershell -NoProfile -ExecutionPolicy Bypass -File tools/Verify.ps1 -CoreOnly
```

浏览器验收另需 Node.js 和能被 `require('playwright')` 解析的 Playwright。可用 `NODE_PATH` 指定模块目录，`ELM_BROWSER` 指向 Chromium 可执行文件，留空使用 Playwright 默认 Chromium。浏览器脚本启动独立的无自动弹窗进程并在退出时关闭它。重新打包前请先关闭旧的演示进程。

| 文件或入口 | 作用 |
|---|---|
| [Ledger.cs](Ledger.cs)、[Year.cs](Year.cs) | 家庭分项账、百户两期、全年重放和样本数据 |
| [Bridge.cs](Bridge.cs) | 原宏观数据的取得、原回单还原、替换与下月生产 |
| [Winter.cs](Winter.cs) | 在固定剧情次序下投影当前人物能看见的账与信息 |
| [Program.cs](Program.cs)、[Desk.html](Desk.html) | 本机服务、命令行报告和五页浏览器界面 |
| [Checks.cs](Checks.cs)、[BrowserCheck.cjs](BrowserCheck.cjs) | 数值与权限检查、实际页面回归 |
| [Prepare.ps1](Prepare.ps1)、[Verify.ps1](Verify.ps1) | 固定源码、编译、检查与可选打包 |

工作树内的 `artifacts/micro/` 保存输出。运行 `WhiteElm.exe --check` 复核断言，`--years` 输出十六组年账 CSV，`--sample` 输出四组宏观回单 JSON，`--headless` 启动本机页面但不弹浏览器。脚本分别写出 [checks.txt](../../artifacts/micro/checks.txt)、[years.csv](../../artifacts/micro/years.csv)、[bridge.json](../../artifacts/micro/bridge.json)。打包后 [SHA256.txt](../../artifacts/micro/SHA256.txt) 对应当次 EXE。命令行输出和浏览器演示共用 C# 结算。所有生成物仅留本机。
