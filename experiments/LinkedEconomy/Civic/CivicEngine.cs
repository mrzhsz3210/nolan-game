using Nolan.Core.Winter.Economy;
using Nolan.Macro;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Linked;

/// <summary>月初交给企业的唯一一份指令。只结算专项资金和工会储备，工资与产出由企业结算。</summary>
public static partial class CivicEngine
{
    // 本轮试算的期初存量，均为洛朗。两年共用，跨年不得重拨。两会各自批准可用于本案的上限。
    private const decimal WinterBudget = 1_200m;
    private const decimal ElmReserve = 3_000m;
    private const decimal ForgeReserve = 15_000m;
    private const decimal PerClaim = 4m;

    public static CivicState Open() => new(0, WinterBudget, 0, 0, ElmReserve, ForgeReserve, 0);

    public static CivicMonth Close(CivicState previous, Choices plan, Roster elm, Roster forge)
    {
        Validate(previous, plan, elm, forge);
        int month = previous.Month + 1;
        var notices = new List<string>();
        var end = previous with { Month = month };
        var whiteElm = new Directive(month, Sites.ElmCity, 0, 0, 1, 0, new(), new());
        var dolin = whiteElm with { City = Sites.ForgeCity };
        decimal approved = 0, sent = 0, arrived = 0, freight = 0, unionSent = 0, unionArrived = 0;
        int overlap = 0;

        if (month is 11 or 12)
        {
            var route = Grain(elm.Workers, month, plan.Freight);
            freight = route.Freight;
            var batch = Winter(previous, elm, plan.Relief);
            // 12 月只结清上月在途。已到站的待领款仍由地方保管。
            approved = month == 11 ? batch.Approved : 0;
            sent = month == 11 ? batch.Dispatched : 0;
            arrived = batch.Arrived;
            decimal cost = sent + freight;
            if (cost > previous.PublicCash)
                throw new InvalidOperationException("冬赈与运费合计超过可用专款，本月未结算。");

            var grant = month == 11 && plan.Relief == ReliefMode.Equal
                ? ByHead(batch.Claimed, elm) : new SplitMoney(batch.Claimed);
            whiteElm = whiteElm with
            {
                OffDays = month == 11 ? 4 : 0, FoodLoss = route.Outstanding / elm.Workers,
                ExtraFoodShare = route.Detour / elm.Workers,
                Relief = grant
            };
            end = end with
            {
                PublicCash = previous.PublicCash - cost, AidTransit = batch.InTransit,
                Unclaimed = previous.Unclaimed + batch.Waiting
            };

            if (month == 11)
                notices.Add(FormattableString.Invariant($"白榆磨坊每人少排 4 班。已核实重负担家庭 {elm.Heavy} 户，按每户 {PerClaim} 洛朗试算共 {batch.Verified:F2}。期初专款 {previous.PublicCash:F2}，本月批准冬赈 {approved:F2}，拨出 {sent:F2}。"));
            notices.Add(FormattableString.Invariant($"白榆冬赈本月到站 {arrived:F2}，重负担组实领 {grant.Heavy:F2}，其余家庭实领 {grant.Other:F2}。月末在途 {end.AidTransit:F2}，到站未领 {end.Unclaimed:F2}。"));
            notices.Add(FormattableString.Invariant($"按每户每月一份口粮折算，白榆磨坊临工组另运到 {route.Detour:F2} 份，运费 {freight:F2} 洛朗。仍缺当月所需的 {whiteElm.FoodLoss * 100:0.##}%。专款余 {end.PublicCash:F2} 洛朗。"));
        }

        if (month == 20)
        {
            // 每月 24 班，上下半月各撤末尾 Cut/2 班。停工从第 11 班起，覆盖上半月的撤班。
            overlap = plan.Strike == 0 ? 0 : plan.Cut / 2;
            int missed = plan.Strike - overlap;
            int offDays = plan.Cut + missed;

            // 以因停工新增的未上班次估算援助上限。实际工钱、延付和补发只由 Firms 入账。
            // 参考数不入账，算出两会各自的实付数时才舍入到赫勒。
            decimal reference = forge.StandardPay * missed / 24m;
            decimal local = Math.Min(previous.ForgeFund, Post(reference * plan.Mutual / 4m));
            if (plan.Transfer)
                unionSent = Math.Min(previous.ElmFund, Post(reference / 10m));

            dolin = dolin with
            {
                OffDays = offDays, Defer = plan.Delay ? .25m : 0,
                Mutual = ByHead(local, forge)
            };
            end = end with
            {
                ForgeFund = previous.ForgeFund - local,
                ElmFund = previous.ElmFund - unionSent, UnionTransit = unionSent
            };
            notices.Add($"铎林每人减班 {plan.Cut}，停工 {plan.Strike} 班，重合 {overlap} 班，合计少上 {offDays} 班。");
            notices.Add(FormattableString.Invariant($"铎林工会按停工额外少上的班次估算工钱损失，补助比例 {25 * plan.Mutual}%，以会内储备为限。家庭实领 {local:F2} 洛朗。"));
            if (unionSent > 0)
                notices.Add(FormattableString.Invariant($"白榆工会汇出 {unionSent:F2} 洛朗，尚未到铎林。"));
            if (plan.Delay) notices.Add("铎林本月应付临工工资的四分之一延至下月。互助另领，不抵欠薪。");
            if (plan.Pact) notices.Add("铎林临工新约已签，约定从下月起按新标准计薪。");
        }

        if (month == 21)
        {
            // 汇款以旧账为准。到账后本月全额转付，期末接收方余额不因这笔转款增加。
            unionArrived = previous.UnionTransit;
            var receipt = ByHead(unionArrived, forge);
            dolin = dolin with { Mutual = receipt };
            end = end with { UnionTransit = 0, ForgeFund = previous.ForgeFund + unionArrived - receipt.Total };
            if (unionArrived > 0)
                notices.Add(FormattableString.Invariant($"白榆汇款 {unionArrived:F2} 洛朗已到铎林工会，本月全部转交家庭。"));
        }

        // Choices 是整段试演的输入。新约只改生效后的班价，不追溯未领的上月工资。
        if (plan.Pact && month >= 21)
        {
            dolin = dolin with { WageFactor = 1.05m };
            if (month == 21) notices.Add("铎林临工按新约计薪，班价提高 5%。旧欠仍按原额结清。");
        }

        var result = new CivicMonth(end, whiteElm, dolin, approved, sent, arrived, freight,
            unionSent, unionArrived, overlap, [.. notices]);
        Audit(previous, result);
        return result;
    }

    private static ReliefBatch Winter(CivicState previous, Roster elm, ReliefMode mode)
    {
        if (previous.Month == 11)
        {
            decimal due = previous.AidTransit;
            return new ReliefBatch(due, due, due, due, 0, 0).Deliver(due, due);
        }

        decimal verified = elm.Heavy * PerClaim;
        decimal approved = mode == ReliefMode.None ? 0 : verified;
        var batch = new ReliefBatch(verified, verified, approved, approved, 0, 0).Check();
        return mode switch
        {
            ReliefMode.Late => batch,
            ReliefMode.Unclaimed => batch.Deliver(approved, 0),
            _ => batch.Deliver(approved, approved)
        };
    }

    private static Delivery Grain(int workers, int month, bool freight)
    {
        // 一户一个月的标准食品量为一份。常路分别能运 80%、85%，备用粮源和运力各月最多补 10%。
        // 常路已在原账承担，另付运费每份 1 洛朗。食品仍由家庭在实际可买范围内购买。
        return Delivery.Route(workers, workers * (month == 11 ? .80m : .85m),
            freight ? workers * .10m : 0, 0, 1);
    }

    private static SplitMoney ByHead(decimal total, Roster roster)
    {
        var split = Split(total, roster.Heavy, roster.Workers - roster.Heavy);
        return new(split[0], split[1]);
    }

    private static void Audit(CivicState start, CivicMonth row)
    {
        var end = row.End;
        if (row.AidSent != row.Approved || start.PublicCash != end.PublicCash + row.AidSent + row.FreightCost ||
            start.AidTransit + row.AidSent != end.AidTransit + row.AidArrived ||
            start.Unclaimed + row.AidArrived != end.Unclaimed + row.Elm.Relief.Total + row.Forge.Relief.Total ||
            start.ElmFund != end.ElmFund + row.UnionSent + row.Elm.Mutual.Total ||
            start.UnionTransit + row.UnionSent != end.UnionTransit + row.UnionArrived ||
            start.ForgeFund + row.UnionArrived != end.ForgeFund + row.Forge.Mutual.Total)
            throw new InvalidOperationException("专项资金、在途款或家庭实领与收付凭证不符。");
    }

    private static void Validate(CivicState state, Choices plan, Roster elm, Roster forge)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(plan);
        if (state.Month is < 0 or >= 24) throw new ArgumentOutOfRangeException(nameof(state));
        if (!Enum.IsDefined(plan.Relief) || !Enum.IsDefined(plan.Priority) || plan.Cut is not (0 or 2 or 4) ||
            plan.Strike is not (0 or 4 or 8) || plan.Mutual is < 0 or > 2)
            throw new ArgumentException("无效的联动试验选项。", nameof(plan));
        CheckRoster(elm, Sites.ElmCity);
        CheckRoster(forge, Sites.ForgeCity);

        decimal verified = elm.Heavy * PerClaim;
        if (!Money(state.PublicCash) || !Money(state.AidTransit) || !Money(state.Unclaimed) ||
            state.PublicCash + state.AidTransit + state.Unclaimed > WinterBudget ||
            state.Month < 11 && state.PublicCash != WinterBudget ||
            state.AidTransit != 0 && (state.Month != 11 || state.AidTransit != verified) ||
            state.Unclaimed != 0 && (state.Unclaimed != verified || state.AidTransit != 0))
            throw new ArgumentException("冬赈专款或待领凭证不符。", nameof(state));

        if (!Money(state.ElmFund) || !Money(state.ForgeFund) || !Money(state.UnionTransit) ||
            state.ElmFund + state.UnionTransit > ElmReserve || state.ForgeFund > ForgeReserve ||
            state.Month < 20 && (state.ForgeFund != ForgeReserve || state.ElmFund != ElmReserve) ||
            state.UnionTransit != 0 && state.Month != 20 ||
            state.Month == 20 && state.ElmFund + state.UnionTransit != ElmReserve)
            throw new ArgumentException("工会储备或汇款凭证不符。", nameof(state));

        static bool Money(decimal amount) => amount >= 0 && amount <= long.MaxValue / 100m && amount == Post(amount);
        static void CheckRoster(Roster roster, string city)
        {
            ArgumentNullException.ThrowIfNull(roster);
            if (roster.City != city || roster.Heavy <= 0 || roster.Heavy >= roster.Workers ||
                roster.StandardPay <= 0 || !Money(roster.StandardPay))
                throw new ArgumentException("须按城市提供两组临工人数和正常月份工钱。", nameof(roster));
        }
    }
}
