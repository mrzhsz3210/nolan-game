# 二十城联合研究的核心入口

货币按[第 27 章](../../../docs/游戏策划/27-经济开局与结算校验.md)与 `Settlement.Post` 记至赫勒，半赫勒取偶，负号零规范为零。0.005 洛朗记 0.00，0.015 与 0.025 均记 0.02。工日及成交物量的中间比率另算。临工工资份额与两城引用的宏观模型一致，采矿、农林加工、轻工、机械、法术制造及运输为 40%，其他 25%。这是试算分配，不代表每一家企业的正式雇约。

所有模块以 [Contracts.cs](../Contracts.cs) 为准。行业下标从 0 开始，见第 21 章。每个月只通过 `Book.Pay` 收付，只有 `Book.Buy` 可以销售现货，`Book.Make` 生产，`Book.Waste` 报损。不要自行写余额、库存、购买侧和销售侧的重复流水。各模块实现合约中的公开无参类，方法签名 `void Step(Book b, Phase phase)`。核心按合约顺序逐个调用。每个对象须可随时由同一份滚动账本重建。

## 面向界面和验收

- `new NationalEngine(Policy policy)` 从 0 开始，`ClosedThrough` 是已结期数。`Advance(1)` 至 `Advance(240)` 每次只结下月并返回一份只读用途的隔离 Book。只读当前月用 `Snapshot()`。不要保留 240 份流水，建议每月取 `NationalReports.Frame(book)` 或自行摘取必要字段。直接读 Book 时字段为公开 field，若用 JSON 请打开 IncludeFields。
- `NationalEngine.Opening(policy)` 交付未运行模块 Init 的基期账，供各组独立复算。`NationalEngine.AttachMarket(book)` 可给手造测试簿装市场。完整引擎负责装入引擎自己的市场，无须重复装入。
- `string text = engine.Save()` 保存最新月末，`NationalEngine.Resume(text)` 恢复该月。恢复第 120 月后从 `Advance(121)` 继续。跨版本仅支持本研究同版，未实现正式存档迁移。读进度不能改变种子或输入。不同政策从相同期初各自重演。
- `Presets.All` 是英文字母键到 Policy 的只读映射。base 常态、orders 铎林扩单、overload 在扩单上提高法术负荷、equipment 和 training 分别在高负荷上加设备或培训。loose、tight、rateUp、rateDown、blockade、crisis、strike、aid 分别单独改信贷宽松、收紧、政策利率上调、下调、断运、金融压力、停工、救济。研究起止月可调，默认 37 至 54 月。种子不同才改变同源扰动。
- `NationalReports.Json(object value)` 统一 camelCase + IncludeFields。`NationalReports.Frame(Book b)` 返回单期匿名对象，根键为 month、year、calendar、active、state、summary、cities、notices。state 为 Nation 所有字段。summary 有 real、nominal、jobs、jobless、residents、jobDays、wages、need、consumption、moneyGap、stockGap、deposit、loan、arrears、centralCash、bankCash、cross、paid、payments、shipments。cities 每城为 id、name、residents、jobless、jobs、real、nominal、wages、revenue、remitted、localDebt、cash、houseCash、deposit、tradeDebt、aidPaid、mutual、need、consumption、moneyGap、stockGap、imports、exports、movedIn、movedOut、firms。firms 为该城 16 个 Firm 全字段。本机界面可直接将 Book 投影为更轻的格式。Frame 无 Extra、逐笔流水和正式人物知情权。
- `NationalReports.Export(Policy policy, int months, string folder)` 导出逐月全国、城市、行业及跨城汇总。建议将输出放在 artifacts 下。`NationalChecks.Run()` 执行开局、市场、重复结算和全组对照检查。使用相同项目引用的控制台位于 Engine/Cli，接口与桌面界面分开。

## 合账要点

请勿在各模块自行创造平衡款。按第 27 章，中央初值 90 万，未偿本金 200 万，全年预算 800 万。地方和银行等研究初始余额另见合约。禁止企业一边直接拿现金，一边再用未提授信开工。政府旧本和利息归 Fiscal，政府实际获贷归 Bank，企业本息与存取归 Bank。企业向 Acct.Home(c) 付实际工资，政府救助与工会互助也必须分别入账。月初家庭取款不能预先视作可用余额。银行只能使用自己拥有的现款给付。分户、分行业和银行子账户是对同一笔余额的明细，未在月末重新入账。

每份供货按实际成交额和基期物量记录。城市 Imports 与 Exports 指跨城现价货款，非境外进出口，Firm.Import 为该地该产品类目调入，Firm.Export 为供应企业实际调出。Requested 是拟订货额按供货价格折回的基期量，Sold 是实际售出基期量，Sales 是实际货款。若客户自己缺钱或被阻断，不应再把全部意愿记作已到账收入。默认按本地与擅长该行业的供应地分配，价格、库存和跨地通行条件限制交货。重点城市断运影响进出货，商行没有自动增信。

## 停工与缺料同时出现

仅在目标行业确有停工时，从本月期初另开一份临时账，保留历史变化、订单、工人、银行、材料、运力与同月扰动，只将本月停工比降到零。临时账只走到生产完成。对照与实绩的正工日差额限于本月停工人数可做的工日，除此以外没有任何内容写回。实际账保留少做工日，由[家庭](../Homes/README.md)按本会余额转付。非停工月不发这笔专款，前期的库存与现金影响仍在。

用同一种子 1028 开两局，以铎林为目标，甲保持自动托管，乙仅停工 25% 一个月。分别试第 37 月和第 120 月。前一种情形原本就有余班，后者即使当月还缺料也可能少排班。查工日、停工少做、停工互助三行。多月停工时每月都有自己独立的月初条件，不能直接拿两局累计差额申请补助。

## 复跑与导出

在仓库根目录用 .NET 10 SDK 执行。公共库只引用现有 Nolan.Core，不启动 Godot、网页、旧的十年程序或旧演示。未合入其他岗位的独立核心分支可运行第一组命令。第二组需要 Industry、Homes、Arcana、Fiscal 和 Bank 五组代码已编入同一项目。找不到模块时会直接列明，避免用空月充当验收。

~~~powershell
$cli = 'experiments/EmpireEconomy/Engine/Cli/EmpireCli.csproj'
dotnet build experiments/EmpireEconomy/EmpireEconomy.csproj -c Release
dotnet run -c Release --project $cli -- --kernel
dotnet run -c Release --project $cli -- --list
~~~

~~~powershell
dotnet run -c Release --project $cli -- --check
dotnet run -c Release --project $cli -- --sample base 37 1028
dotnet run -c Release --project $cli -- --export base 240 artifacts/empire/base 1028
dotnet run -c Release --project $cli -- --batch artifacts/empire/pairs 240 1028
dotnet run -c Release --project $cli -- --save base 120 artifacts/empire/m120.json 1028
dotnet run -c Release --project $cli -- --resume artifacts/empire/m120.json 240 artifacts/empire/m240.json
~~~

- `--book base 37` 输出第三十七月的完整研究账，含逐笔付款、国内交货和境外入料。国内货单和境外入料的 PaymentNumber 均对应当月从 1 数起的 Payments 序号。`--sample` 输出简介。两者均为研究者读数。
- `--check` 依次运行开局与市场试题、已编入模块的自测、重复月结和快照试题。第 120 月是 1037 年 12 月，下一月开始直至 1047 年 12 月同时跑连续局和恢复局，核对逐笔付款、交货、私有分账和期末完整检查点。校验和用于检查意外损坏。只恢复同版程序自己的研究文件。
- `--export` 导出 policy.json、opening.json、全国月账、城市月账、行业月账、跨城交货、境外入料和来报。按月序联查，城市和行业另带从 0 开始的下标。行业表中的库存为月末余量，种植业在田产出仅在收获时作为现货入库。行业报价是收月时的下一期报价，不能拿它倒推本期每一笔货款。
- `--batch` 依预设顺序导出条件对照表。可并行不同历史，同一局只按月推进。对照表的「工资」「消费」「实际增加值」「企业未还本金」为全国合计。机械、目标地持证、在训、设备、负荷、法术工日、实付工资、企业贷款余额与实际停工比取目标城市机械业。目标地互助为该城实际实领。政策利率 0.03 表示 3% 年率。贷款实放是本月实际放款，不能把它同在贷余额直接相加。第 37 至 54 月仅为演示的试验窗口。第 55 月恢复默认条件时，既往合同、已付设备和未清贷款继续存在。
- 可选独立复算只用 Python 3 标准库。`python -B -X utf8 experiments/EmpireEconomy/Engine/VerifyTables.py artifacts/empire/base` 从每一行原始十进制数核对现金、人口、库存、工资、应收与本息。`python -B -X utf8 experiments/EmpireEconomy/Engine/VerifyContrasts.py artifacts/empire/pairs` 核对完整 240 个月预设，活动前 36 个月必须相同，月底变动应有可观察的来源。核算结果不预设政策一定获益。

## 资产、库存和贸易的试设

- 第 27 章给出 404 万人口、181.8 万在岗、12.12 万求职、全年增加值 4.04 亿洛朗的开局量级。三业按 45%、30%、25% 形成各地年基数。4.04 亿是基期权重，实际产出还要受季节、投入、销售和资金约束。不得年末补到目标数。
- 期初家庭现金为本地额定月薪总额的一半，存款按一个月，商铺垫款按两成，工会按 5%。企业现金为基期月增加值的 2.5 倍，初始短贷为一半。期初银行现金为全国家庭存款的 1.2 倍。银行存款是债权，只在实物现金总和中计算银行的现金。另列 2 亿洛朗等值境外结算池，货款实际转入转出，不能加进帝国居民收入。期初境内外总现款只由这些开局值组成，之后逐笔守恒。
- 以基期增加值加估计中间投入得到常月毛产出。种植业初始存货取 10 个常月，跨过收获前的供货期。服务业可履约量取 0.45 个常月，采矿、机械、法术制造取 1.35 个，其他取 1 个。服务存量代表可调用的服务或已备妥的履约能力，不能据此认定所有服务能够长期储藏。
- 工场开工之前先验资。同城有货时先按本地与异地的通常份额询价，跨城供应地权重取基期规模，余量再依存货寻找其他来源。运力限制作用在整张采购请求上。消费与后续投资前，按本月真实工业询单给下一期留货，最多留现有数量的 85%。同一数量不能先卖给家庭又让下一期工场领走。
- 常规境外合同由产业组支付。境内不能配齐的部分，种植、畜牧、木材、矿盐、轻工和机械另有报价与有限的现货进口额度。追加订单只花企业余款，还会受目标城市运力约束。境外入料表按「合同用料企业」或「补购品目」区分行业列的含义。两者都有付款凭证，均不计国内产出。全国表的「境外流入」指境外付款流入本国，「境外流出」是本国付往境外的款项。
- 境外粮商和加工品买主另按结算池可用现金、履约城市剩余存货下单，买不到就不付款。境外市场用总额与品类上限近似，没有为其他国家模拟完整产业链。不可由该项反推正篇贸易规模。
- 银行在存取、放款、还本和利息结算后，按实收净息、未付存息、准备变化及历期留存确定能否支付经营成本。同时保留当期准备和资本要求。可用净额的 85% 是试验采购上限，按存贷与地方债规模分配至当地清算、稽核、邮运、设备与耗材。只有实际交货才记 BankOperations。该笔从银行现金和净资产一起扣除，收款企业的销售额和下月周转同步变化，不计为企业新贷。无另发分红。
- 本轮未接正式年表、事件树、跨篇履历、个案权限、多个独立银行的同业市场或全国逐户人口。后十年是研究延长，所有条件仅用于检验同源因果和资金边界。调查材料与研究总账应分别取用，前端不得把全账当作其中一位人物的私人卷宗。
