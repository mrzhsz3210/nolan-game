using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Macro;

// 受控试验。四家工场互为对照，绝不把同一百户再加进城市人口。
public enum Cause { Market, Fuel, Settlement, Machine }
public enum Remedy { Defer, Contract, Freight, Settle, Share }
public enum Source { Register, Delivery, Invoice, Timesheet }
public sealed record WorksMonth(int Month, bool Buyer, bool Detour, bool Cleared, bool Agreement,
    decimal Order, decimal Delivered, decimal Due, decimal Collected, decimal Cost, int Days,
    decimal Pay, decimal Supplement, decimal Shortfall, decimal Balance, decimal NextOrder,
    decimal Reassigned, decimal FreightFee, string Receipt)
{
    public decimal TotalPay => Pay + Supplement;
    public decimal ValueAdded => Delivered - Cost;
}

public static class Workshop
{
    // 连续三期，设备投用／合同流失／封线／一张未收讫的旧票在未处理前持续。
    // 借用冬赈的 2.5 洛朗/工日与四成中间投入。100 户同类临工，没有固定薪俸。
    public static WorksMonth Close(Cause cause, Remedy remedy, WorksMonth? last = null)
    {
        if (!Enum.IsDefined(cause) || !Enum.IsDefined(remedy) ||
            (last == null && remedy != Remedy.Defer) || last?.Month >= 3)
            throw new ArgumentException("Invalid workshop sequence.");
        bool buyer = last?.Buyer == true || remedy == Remedy.Contract;
        bool bypass = last?.Detour == true || remedy == Remedy.Freight;
        bool cleared = last?.Cleared == true || remedy == Remedy.Settle;
        bool sharing = last?.Agreement == true || remedy == Remedy.Share;
        decimal oldDue = last?.Due ?? (cause == Cause.Settlement ? 1200 : 0);
        var received = cleared ? oldDue : 0;
        var due = oldDue - received;
        // 采购只替换流失的常单，同等份额从备选承包方扣除。未履行的普通单当期转走。
        decimal ordinary = cause == Cause.Market ? 4800 : 6000;
        decimal order = buyer ? 6000 : ordinary;
        decimal arrived = cause == Cause.Fuel && !bypass ? 4800 : 6000;
        decimal capacity = 6000 - due;
        decimal rate = cause == Cause.Machine ? 3.125m : 2.5m;
        var job = Production.Supply(order, order * .4m, rate, 1m, 2400, 7500, arrived, 6000, capacity);
        var freight = cause == Cause.Fuel && bypass ? 120m : 0m;
        // 换班协议只分配节约的工钱，不制造订单、工资工日或额外产值。
        var saved = Post(job.Delivered / 2.5m - job.Workdays);
        var supplement = sharing ? Math.Max(0, saved) : 0;
        var roll = WorkRoll.Assign(100, 0, job.Workdays, 100, 1);
        // 按班补足到 24。总额相同时按各组实际缺口补差，不能平均发钱后把余缺相抵。
        var gap = roll.Spend(24,0).Unmet - supplement;
        var purchases = Post((2400 - gap) * .60m);
        decimal moved = order - ordinary;
        var receipt = remedy switch
        {
            Remedy.Defer => "照原约办理。本期没有新安排。",
            Remedy.Contract when moved > 0 && last?.Buyer != true => "原有采购改派 1,200 洛朗，别处承接量等额减少。两地合计订单不变。",
            Remedy.Contract => "没有空出的订货份额。采购处未追加同一份委托。",
            Remedy.Freight when freight > 0 => "改走陆路，原料补足。承办方这一期另付运费 120 洛朗。",
            Remedy.Freight => "承运单显示原料已经到齐，没有改道。",
            Remedy.Settle when received > 0 => "买方补付旧票 1,200 洛朗。收回款项没有再记一笔销售。",
            Remedy.Settle => "逐张核过旧票，眼下没有可追的到期欠款。",
            _ when supplement > 0 => "双方同意把省下的工钱补给短班工人。工场少留 480 洛朗，仍按实记工。",
            _ => "没有工法节约可分，协商未产生补款。"
        };
        return new((last?.Month ?? 0) + 1, buyer, bypass, cleared, sharing, order, job.Delivered,
            due, received, job.Inputs + freight, job.Workdays, job.Payroll, supplement, gap,
            job.Residual - freight - supplement, purchases, moved, freight, receipt);
    }

    // 行动前只有送达的回函可看。这里不输出实际原因、后续金额或其他篇的调查。
    public static string Inquiry(Cause cause, Source source) => source switch
    {
        Source.Register => cause == Cause.Market
            ? "订货簿只排到 4,800 洛朗。往年那位客商把最后一批撤了。" : "订单共 6,000 洛朗，交期和上月一样。",
        Source.Delivery => cause == Cause.Fuel
            ? "港口收讫。换装站少了最后两成煤，工场留下四张空白领料单。" : "本期所需的料已验收入库，承运单齐全。",
        Source.Invoice => cause == Cause.Settlement
            ? "上月的货交齐了。买方盖了验收章，1,200 洛朗的旧票至今没兑，材料行不肯再赊。" : "买方的到期旧票已经全数结清。",
        _ => cause == Cause.Machine
            ? "交货簿仍是 6,000 洛朗。新机启用后，最后一班提前四天多收工。" : "交货共 4,800 洛朗。同样一道活，做完它用的工时没变。"
    };
}
