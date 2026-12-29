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
