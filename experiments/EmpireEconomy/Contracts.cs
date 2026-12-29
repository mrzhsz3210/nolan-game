// 二十城联合经济试验。只有本目录的项目经理维护此文件。各模块只用本文件，无需彼此引用。
// 各组用同一命名空间，分别实现 public sealed class IndustryModule / HomesModule /
// ArcanaModule / FiscalModule / BankModule : IModule，公共无参构造，严禁将跨月状态藏在静态变量。
// 模块目录仅放库代码，不放 Program。Desk/ 是另一个独立 Web 项目，引用 ../EmpireEconomy.csproj。
// 核心自动发现上述五个类。各类只在自己对应的 Phase 工作，其他阶段直接跳过。
// 账户单位均为洛朗，按 0.01 洛朗入账，物量用基期洛朗等价量，价格和倍率基准均为 1。
// 月号 1..240。城市与行业均按第 27、21 章顺序从 0 数。铎林 1，白榆 4，机械 6，法术制造 7。
// 每月先清空本月字段。每个模块一次遍历所有城。调整试算值时请保留来源与未履行额。
namespace Nolan.EmpireEconomy;

public interface IModule
{
    void Step(Book b, Phase phase);
    void Check() { } // 可选，执行自测，失败抛异常
}
public enum Phase
{
    // t=0 依下列次序调用全部模块一次。初始人口、就业、额定产出和货币由核心设置。不得自行增发现金。
    Init,
    FiscalOpen,      // Fiscal 编预算、拟采购，设每行业 PublicOrder。本月利息及偿还中央和地方债由 Fiscal 支付给银行
    HomeOpen,        // Homes 确认在岗、可用劳动、互助与实停比例。迁居只在月末
    IndustryPlan,    // Industry 用上月订单和库存定 Plan、JobsWanted、CreditNeed、EquipmentNeed
    BankOpen,        // Bank 银行结息/还债、提现，按需从银行实际拨付企业，政府借款按 Fiscal 已填请求
    ArcanaPlan,      // Arcana 设备、培训、持证者与负荷，给出增效及代价。采购可用上期存货
    Produce,         // Industry 购投入、产出入库、支付工资至 Home(c)，填本期应计、实付与欠薪
    ArcanaClose,     // Arcana 按实际工作修正负担、恢复与资格。工资由 Industry 一处支付
    FiscalClose,     // Fiscal 实收税、上缴、公共采购及领到家庭的救济。与银行约定见下
    HomeClose,       // Homes 分可用资金、购物、赊购偿旧、互助，给出可存款额度
    IndustryClose,   // Industry 投资、折旧、库存损耗和下期订单。跨地市场由 b.Buy 统一
    BankClose,       // Bank 收存、清算和风险观察。贷款本金不可当作营业收入
    Migrate          // Homes 人口和就业迁移、行业调配，迁移者不重复参与当期生产
}

public sealed record Policy
{
    // 用户可从 Presets.All 选择后用 with 改一项。默认自动托管。挑单个变量对照时保持 Seed 与其它字段相同。
    public int Seed { get; init; } = 1028;
    public int Start { get; init; } = 37;  // 从该月起连续 Duration 个月，之后恢复常态。不得直接写结果
    public int Duration { get; init; } = 18;
    public decimal Demand { get; init; } = 1;  // 0.60..1.60，活动期目标地机械行业额外订单意愿，Industry
    public decimal Labor { get; init; } = 1;   // 0.75..1.50，活动期目标地加派法术劳动强度，Arcana
    public decimal Equipment { get; init; } = 1; // 0..3，目标地设备购置力度，Arcana
    public decimal Training { get; init; } = 1;  // 0..3，目标地持证培养，Arcana
    public decimal Credit { get; init; } = 1;    // 0..2，活动期全国商业放贷意愿，Bank
    public decimal Freight { get; init; } = 1;   // 0..1，活动期目标地进出跨城运力，核心统一处理
    public int RateBps { get; init; }           // -200..500，活动期政策利率变动，1 基点=0.0001，Bank
    public decimal Panic { get; init; }          // 0..1，活动期银行压力，Bank
    public decimal Strike { get; init; }         // 0..0.50，目标地机械工实际停工比，Homes
    public decimal Aid { get; init; } = 1;      // 0..2，活动期财政救济优先度，Fiscal
    public int Target { get; init; } = 1;       // 0..19，默认铎林
}
public static class Acct
{
    public const string Bank="bank", Central="central", Outside="outside";
    public static string Firm(int c,int k) => $"f.{c}.{k}";
    public static string Home(int c) => $"h.{c}";
    public static string Local(int c) => $"g.{c}";
    public static string Union(int c) => $"u.{c}";
    public static string Shop(int c) => $"s.{c}";
    // Outside 只用于对外贸易或境外结算。任何本国支出均有国内对方，禁止将缺钱兜底给 Outside。
}
public sealed class Firm
{
    internal Firm CopyForEngine() => (Firm)MemberwiseClone();
    // 结构、月末结转。Normal 是基期月均增加值，Annual 是基期年值，均为洛朗。
    public int C, K, BaseJobs, Jobs;
    public decimal Normal, Annual, BaseWage, TempShare, Capacity=1, Price=1, Stock, Orders, Loan, Arrears;
    // Arcana 管理以下结转，持证者属于 Jobs，不得增加总就业。
    public int Licensed, Trainees;
    public decimal Equipment, Fatigue;
    // 本月字段，每月由核心清零，再由对应阶段写。JobDays 为实际人日，Payroll 只含本月应付，Wages 含已付旧欠。
    public int JobsWanted;
    public decimal Plan, PublicOrder, CreditNeed, Borrowed, Interest, Principal, EquipmentNeed;
    public decimal Stop, Boost=1, ArcaneCost, MagicDays, JobDays, Payroll, Wages, OldWages, TempPaid;
    public decimal Real, Nominal, Inputs, Output, Invest, Tax;
    // 实物五项由核心记录。采购 b.Buy 自动从实际供货者减库存，登记 Sales、Sold、Requested、Export、Import。
    // 生产者只能用 b.Make(f,数量) 增加库存和 Output，报损或折旧用 b.Waste(f,数量)。
    public decimal Sales, Sold, Requested, Export, Import, Waste;
    public string Account => Acct.Firm(C,K);
}
public sealed class Town
{
    internal Town CopyForEngine() => (Town)MemberwiseClone();
    // 结构与结转。闲置劳力 Jobless，工人从属于居民。岗位空缺不凭空创造就业。
    public int Id, Residents, BaseResidents, Jobless;
    public string Name = "";
    public Firm[] Firms = [];
    public decimal LastRevenue, BaseRevenue, LocalDebt, LocalLimit, Deposit, TradeDebt;
    // 本月字段，月初清零。家庭资产为 Home 的可用现金和 Deposit，二者不重算。
    public decimal Revenue, Remitted, PublicBuy, AidPaid, LocalBorrowNeed, LocalBorrowed, LocalInterest, LocalPrincipal;
    public decimal Need, Consumption, CashSpent, CreditSales, Repayment, MoneyGap, StockGap, Mutual, SaveOffer;
    public decimal Withdrawn, Saved, DepositInterest, Imports, Exports;
    public int MovedIn, MovedOut;
}
public sealed class Nation
{
    internal Nation CopyForEngine() => (Nation)MemberwiseClone();
    // 结转及本月流量（第二行起每月归零）。Fiscal 管政府债务和本息；Bank 仅按请求拨付融资并同步实际新债。
    public decimal PublicDebt=2_000_000m, PublicLimit=4_000_000m, BankLoss, BankRisk;
    public decimal Revenue, PublicBuy, AidPaid, BorrowNeed, Borrowed, Interest, Principal, ExternalRevenue;
    public decimal BankInterest, BankPrincipal, LoanFlow, DepositFlow, Defaults, Rate, BankOperations;
}
public readonly record struct Payment(string From,string To,decimal Amount,string Reason);
// Buyer 为实际出钱账户，城市 c 可为该账户代购。请求和实收都是现价洛朗。Units 为基期等价量。
public readonly record struct Purchase(decimal Requested,decimal Paid,decimal Units)
{
    public decimal Short => Requested-Paid;
}
public readonly record struct Shipment(int From,int To,int Industry,decimal Units,decimal Paid,string Reason)
{
    public int PaymentNumber { get; init; } // 对应本月 Payments 中从 1 开始的唯一付款凭证
}
public readonly record struct ImportLot(int City,int Industry,decimal Units,decimal Paid,int PaymentNumber)
{
    public bool Spot { get; init; } // 为真时按缺料后追加的进口品目列示，否则沿用企业原进口合同
}
public readonly record struct Notice(int City,int Industry,string Source,string Text);

public sealed class Book
{
    public int Month;
    public Policy Policy = new();
    public Nation State = new();
    internal Phase Stage;
    public Town[] Cities = [];
    public Dictionary<string,decimal> Cash = new();
    public Dictionary<string,decimal> Extra = new(); // 模块私有滚动小账，用模块目录英文名作为键首，如 Homes.4.0，不放历史明细
    public List<Payment> Payments = [];
    public List<Shipment> Shipments = [];
    public List<ImportLot> Foreign = [];
    public List<Notice> Notices = [];
    public int Year => 1028+(Math.Max(1,Month)-1)/12;
    public int Calendar => (Math.Max(1,Month)-1)%12+1;
    public bool Active => Month>=Policy.Start && Month<Policy.Start+Policy.Duration;
    public bool Target(int c) => Active && c==Policy.Target;
    // 第 27 章的货币规则。半赫勒取偶，消除负号零。工日、倍率与货物流量另保留精度。
    public static decimal Round(decimal value)
    {
        decimal x=decimal.Round(value,2,MidpointRounding.ToEven);
        return x==0 ? 0m : x;
    }
    public decimal Balance(string account) => Cash.GetValueOrDefault(account);
    public decimal Get(string key,decimal fallback=0) => Extra.GetValueOrDefault(key,fallback);
    public void Set(string key,decimal value) => Extra[key]=value;
    public void Note(int c,int k,string source,string text) => Notices.Add(new(c,k,source,text));
    // 所有款项唯一入口，余额不足只支付实际可用数。必须使用返回值。工资入 Home，互助由 Union 出，政府救济到 Home。
    public decimal Pay(string from,string to,decimal amount,string reason)
    {
        if (amount<0 || string.IsNullOrWhiteSpace(reason)) throw new ArgumentException("Invalid payment");
        amount=Math.Min(Round(amount),Balance(from));
        if (from==to || amount==0) return 0;
        Cash[from]-=amount;
        Cash[to]=Balance(to)+amount;
        Payments.Add(new(from,to,amount,reason));
        return amount;
    }
    public void Make(Firm f,decimal units)
    {
        if(units<0) throw new ArgumentOutOfRangeException(nameof(units));
        f.Output+=Round(units); f.Stock+=Round(units);
    }
    public decimal Waste(Firm f,decimal units)
    {
        if(units<0) throw new ArgumentOutOfRangeException(nameof(units));
        var x=Math.Min(f.Stock,Round(units)); f.Stock-=x; f.Waste+=x; return x;
    }
    // 现金购货，自动从 buyer 向供货企业付款、跨地调货。家庭赊购部分由 Acct.Shop(c) 垫付，家庭偿旧付给商铺。
    // 有意愿但未成交的金额已计入供货行业 Requested，不另把消费/税款当作第二次销售。
    public Purchase Buy(string buyer,int c,int k,decimal amount,string reason)
        => Market(buyer,c,k,amount,reason);
    internal Func<string,int,int,decimal,string,Purchase> Market =
        (_,_,_,amount,_)=>new(Round(amount),0,0);
    // 以同组种子、期号和盐取零到一的固定样本，不读系统时钟。
    public decimal Draw(int c,int k,int salt=0)
    {
        uint x=unchecked((uint)(Policy.Seed + Month*1000003 + (c+2)*65537 + (k+2)*9973 + salt*191));
        x^=x>>16; x=unchecked(x*0x7feb352d); x^=x>>15; x=unchecked(x*0x846ca68b); x^=x>>16;
        return (x%1000000)/1000000m;
    }
}

// 对其他模块和界面的进一步约定
// 1. 期初直接读取 b.Balance。中央 900000、债 2000000；每城可用上年实收 8%、债 20%、限 60%。
//    初始 Firm 现金 Normal*2.5，贷款 Normal*.5；家庭现金全城月额定工资的 .50，存款 1.0，
//    商铺垫款额定工资 .20，工会 .05，银行现金为全国家庭初存的 1.2 倍，外部账户 2 亿。
//    Normal=基期月增加值；BaseWage=每名在岗者额定月薪；TempShare 沿用宏观试验，行业下标 3 至 7、10 取 .40，其余 .25。
//    初始 Stock 依季节和行业设置（种植 10 个月、服务 .45、矿机法术 1.35、其余 1），Orders 和 Plan 均为基期洛朗等价毛交货量，Capacity 为倍率。
// 2. 银行是合并现金池。Bank 负责企业旧息实收、旧本收回、实际新放和对应 Firm.Loan，并登记
//    Interest、Principal、Borrowed、Nation.BankInterest/BankPrincipal/LoanFlow（仅企业）。
//    企业授信先记 b.Set($"Bank.limit.{c}.{k}",值)，不能直接开工，实际提款 b.Pay(Bank,Firm,..) 从池转出。
//    政府还本、付息由 Fiscal 自己向银行 b.Pay 并减债；融资申请填 BorrowNeed、LocalBorrowNeed，
//    BankOpen 由 Bank 用 b.Pay 从银行向中央或地方付款，填 Borrowed、LocalBorrowed 并同步增加相应债。
//    企业呆账本轮先保留为风险资产，不直接冲销本金。若冲销，请用 b.Set($"Bank.writeoff.{c}.{k}",当月额) 每月覆盖。
//    期初存款已在银行体系内，利息用 Bank→Home 当月实付，未付不得自行加本金。
//    BankOpen 向 Home 支付 Withdrawn 并减 Town.Deposit；HomeClose 给 SaveOffer（不预扣），
//    BankClose 才实际从 Home 转到 Bank、登记 Saved 并增 Deposit。DepositFlow=全国实际存入减提取。
// 3. 核心不替任何模块收支。Fiscal 填 LocalInterest/LocalPrincipal/LocalBorrowNeed、Nation.Interest/Principal、
//    Revenue 等；Town.Revenue 是本地当月税入，Remitted 为已缴中央，Nation.Revenue 包含上缴和 ExternalRevenue。
//    工资、财政救助与互助进入 Acct.Home(c)，其他模块不得重复付；互助应在 Homes 内真实转账。
//    Migrate 后全国 Jobs+Jobless 与总人口均守恒，迁移者技能不能凭空增加。工人异地迁移的资金转给目的地家庭。
// 4. 每模块可在自身 Init 设私有 Extra，但不得重置核心初始现金和债。Arcana 初始化技能、设备；Industry 负责
//    实际非魔法投资（与 Arcana 设备、训练花费分开）。只有核心清零月流量，禁止模组间依靠额外静态对象传值。
// 5. 下列为核心提供的正式 C# 研究入口（实现放 Engine/，时间从 0 开局，外部永远拿到独立副本）。
//    new NationalEngine(Policy policy)  ;  int ClosedThrough  ;  Book Snapshot()  ;  Book Advance(int month)
//    string Save()  ;  static NationalEngine Resume(string checkpoint)  ;  static Book Opening(Policy policy)
//    static class Presets.All : IReadOnlyDictionary<string,Policy>，键 base, orders, overload, equipment, training,
//    loose, tight, blockade, crisis, strike, aid, rateUp, rateDown。配对 orders 对 overload、overload 对 equipment/training。
//    static class NationalReports: static object Frame(Book b)（单月紧凑对象）;
//    static string Json(object value) 使用 camelCase、IncludeFields=true。static void Export(Policy p,int months,string folder)
//    static class NationalChecks: static void Run()。Desk 可直接调用；详细 Frame 约定见 Engine/README.md。
//    UI 先直接用 Book 的字段读取。每次 Advance 拿一份 Book，保留 Frame 而非二百四十份明细。
//    给 CLI 独立运行请引用本库，不要把其他目录的自测入口、HTML 或初始试算程序编进本库。
