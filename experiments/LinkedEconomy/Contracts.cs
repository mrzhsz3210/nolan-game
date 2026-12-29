using Elm;
using Nolan.Macro;

namespace Nolan.Linked;

// 第一轮联合研究，独立于正式存档。所有金额为洛朗（入账至赫勒），月份 1..24 从 1028 年 1 月起。
// 单个进程内传递，传入的数组只读。不得更新上月对象，不靠全局可变状态隐式推进。
public enum ReliefMode { None, Equal, Verified, Late, Unclaimed }
public enum PaymentOrder { Goods, Repairs }
public sealed record Choices(
    ReliefMode Relief = ReliefMode.Verified, bool Freight = false, bool Credit = true,
    PaymentOrder Priority = PaymentOrder.Goods, int Cut = 2, int Strike = 4, int Mutual = 2,
    bool Transfer = true, bool Pact = true, bool Delay = true);
// Cut 0/2/4、Strike 0/4/8，Mutual 0/1/2 档。其余均可独立切换。
// 月 11 白榆订单冲击、冬赈，11—12 粮食短缺，12 迟发。月 20 铎林减班与停工、可有延薪，
// 月 21 跨城款到会及实际再发、补薪、协议生效。基准经济和冲击为研究输入，不改固定剧情。

public static class Sites
{
    public const string ElmCity = "白榆", ForgeCity = "铎林";
}
// 全组临工的工资总额按本地基准；Heavy 约两成，负担为均值的 1.2 倍，其余承担剩余份额。
// 荷重组在演练中假设已核实身份。支持精确到指定组的款项，其他家庭不得代用。
public sealed record Roster(string City, int Workers, int Heavy, decimal StandardPay);
public sealed record SplitMoney(decimal Heavy = 0, decimal Other = 0)
{
    public decimal Total => Heavy + Other;
}
// 每城每月指令。OffDays 是本月合并所有原因后少上的工班数/人，已经扣掉重叠。
// FoodLoss 是本组调运后食品缺货比例 0..1。WageFactor 为当期临工适用系数。Defer 为新延发占当月应付比例。
// Firms 应于下一月实付前月欠薪。Relief 和 Mutual 只填本月实领，不含在途。
public sealed record Directive(
    int Month, string City, int OffDays, decimal FoodLoss, decimal WageFactor, decimal Defer,
    SplitMoney Relief, SplitMoney Mutual)
{
    // 专项运力只送本组。其他居民的货架、工场原料和本地报价仍用常路的短缺率。
    public decimal ExtraFoodShare { get; init; }
    public decimal CommonFoodLoss => FoodLoss + ExtraFoodShare;
}
// 试算专账。期末公共专款、在途冬赈、当地待领、两地工会存量与在途互助。不得并入市库普通收入。
// CivicEngine.Open()，CivicEngine.Close(CivicState previous, Choices plan, Roster elm, Roster forge)。
// CivicEngine.Check() 执行独立自测，失败抛异常。技术负责人仅写 Civic/。
public sealed record CivicState(int Month, decimal PublicCash, decimal AidTransit, decimal Unclaimed,
    decimal ElmFund, decimal ForgeFund, decimal UnionTransit);
public sealed record CivicMonth(CivicState End, Directive Elm, Directive Forge, decimal Approved,
    decimal AidSent, decimal AidArrived, decimal FreightCost, decimal UnionSent, decimal UnionArrived,
    int OverlapDays, string[] Notices);

// Firms 在结算生产后给 Homes 的输入。按 Food/Housing/Heat/Goods/Services 五类排列。
// Needs 为现价货币需要，Shelf 为同价实际可得上限，Indices 是以 100 为基期的有效价格。
// Workdays 为全组实际总工日，CashPay 实收 = 当月应付 - 新延发 + 补旧欠。
public sealed record HomeInput(Roster Roster, Directive Policy, decimal Workdays, decimal CashPay,
    decimal[] Needs, decimal[] Shelf, decimal[] Indices);
// City 是带入本月的原城末状态；Payable 是企业积欠。月 0 为初始城。
// FirmEngine.Open(string city) -> FirmState，FirmEngine.GetRoster(string city) -> Roster。
// FirmEngine.Produce(FirmState previous, Directive policy) -> Output。
// FirmEngine.Close(Output output, HomeMonth homes) -> Closeout。
// FirmEngine.Check() 为独立自测，失败抛异常。宏观岗仅写 Firms/。
public sealed record FirmState(int Month, City City, decimal Payable);
public sealed record Output(FirmState Start, City Produced, HomeInput Input, decimal Earned, decimal Deferred,
    decimal ArrearsPaid, decimal LostWorkdays, decimal LostOutput);
public sealed record Closeout(FirmState End, Purchase[] Combined, decimal LocalRevenue);
// LocalRevenue 为当月该城市本地实际税费入账，明确来源与边界；若仅能测算请在说明标清。
// End.City 必须保存已替换的消费、积蓄和五类商户状态（含应收）、次月补单信号。处理原始消费时只算一次。

// 家庭每组保留自己的期末账。GroupMonth.Bill 全为该组汇总，保留上月账与五类小票。
// HomeEngine.Open(Roster roster) -> HomeState，初始积蓄及应收为零。
// HomeEngine.Close(HomeState previous, HomeInput input, Choices plan) -> HomeMonth。
// HomeEngine.Check() 为独立自测，失败抛异常。微观岗仅写 Homes/。
public sealed record HomeState(int Month, string City, Book Heavy, Book Other);
public sealed record GroupMonth(int Count, decimal Workdays, decimal CashPay, decimal Relief, decimal Mutual, Bill Bill);
public sealed record HomeMonth(HomeState End, GroupMonth Heavy, GroupMonth Other, Purchase[] Receipts);

// 银行只预留记账后的观察接口，本轮不接入利率、存贷及清算。
// 家庭流动积蓄不默认全是银行存款；商户应收不转为银行授信。
public sealed record BankingObservation(string City, int Month, decimal LiquidSavings,
    decimal TradeReceivables, decimal WagePayable);
public interface IBankObserver
{
    void Observe(BankingObservation observation);
}
