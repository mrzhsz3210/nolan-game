using System.Collections.Immutable;
using Elm;
using Nolan.Macro;
using Nolan.Core.Winter.Economy;

namespace Nolan.Linked;

/// <summary>两城使用同一份月份。交易情形可从冲击月起切换，也可从两年之初起比较。</summary>
public sealed record Experiment(Choices Policy, bool TradeFromOpening = false)
{
    public void Validate()
    {
        ArgumentNullException.ThrowIfNull(Policy);
        if (!Enum.IsDefined(Policy.Relief) || !Enum.IsDefined(Policy.Priority) ||
            Policy.Cut is not (0 or 2 or 4) || Policy.Strike is not (0 or 4 or 8) ||
            Policy.Mutual is < 0 or > 2) throw new ArgumentException("方案参数超出试验范围。");
    }

    internal Choices Terms(string city, int month) =>
        TradeFromOpening || month >= (city == Sites.ElmCity ? 11 : 20)
            ? Policy : Policy with { Credit = false, Priority = PaymentOrder.Goods };
}

public sealed record TownRecord(Output Output, HomeMonth Homes, Closeout Settlement)
{
    public City City => Settlement.End.City;
    public decimal Owed => Homes.End.Heavy.Owed + Homes.End.Other.Owed;
    public decimal Savings => Homes.End.Heavy.Savings + Homes.End.Other.Savings;
    public decimal NewSales => Homes.Heavy.Bill.Sales + Homes.Other.Bill.Sales;
    public decimal MoneyGap => Homes.Heavy.Bill.Gap + Homes.Other.Bill.Gap;
    public decimal ShortStock => Homes.Heavy.Bill.Missing + Homes.Other.Bill.Missing;
    public decimal Recovered => Homes.Heavy.Bill.Returned + Homes.Other.Bill.Returned;
    public decimal NewCredit => Homes.Heavy.Bill.Credit + Homes.Other.Bill.Credit;
    public decimal Paid => Homes.Heavy.Bill.Cash + Homes.Other.Bill.Cash;
    public BankingObservation BankNote =>
        new(City.Name, Settlement.End.Month, Savings, Owed, Settlement.End.Payable);
}
public sealed record Period(int Number, CivicState Opening, CivicMonth Civic, TownRecord Elm, TownRecord Forge)
{
    public int Year => 1028 + (Number - 1) / 12;
    public int CalendarMonth => 1 + (Number - 1) % 12;
    public string Stamp => $"{Year:D4}-{CalendarMonth:D2}";
    public TownRecord At(int index) => index switch
    {
        0 => Elm, 1 => Forge, _ => throw new ArgumentOutOfRangeException(nameof(index))
    };
}

public sealed record History(Experiment Scenario, ImmutableArray<Period> Months)
{
    public Period At(int month) => month is >= 1 and <= 24 && month <= Months.Length
        ? Months[month-1] : throw new ArgumentOutOfRangeException(nameof(month));
}

// 可重放的离线试验。每局重新创建状态，输入只含方案及目标月份，不接受客户端提供的账面金额。
// 私有月末状态与交出的回单隔离。失败时尚未替换本局的期初账，不留下半笔交易。
public sealed class TwoCitySession
{
    public const int Horizon = 24;
    private readonly Experiment scenario;
    private readonly Roster elm, forge;
    private FirmState whiteFirm, industry;
    private HomeState whiteHome, workers;
    private CivicState budget;
    private readonly object mutex = new();

    public TwoCitySession(Experiment scenario)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        scenario.Validate();
        this.scenario = scenario;
        elm = FirmEngine.GetRoster(Sites.ElmCity);
        forge = FirmEngine.GetRoster(Sites.ForgeCity);
        whiteFirm = FirmEngine.Open(elm.City);
        industry = FirmEngine.Open(forge.City);
        whiteHome = HomeEngine.Open(elm);
        workers = HomeEngine.Open(forge);
        budget = CivicEngine.Open();
    }
    public int ClosedThrough { get { lock (mutex) return budget.Month; } }

    public Period Advance(int month)
    {
        lock (mutex)
        {
            if (month != budget.Month + 1 || month > Horizon)
                throw new InvalidOperationException("月份已关账、跳月或超出两年。");
            var funds = CivicEngine.Close(budget, scenario.Policy, elm, forge);
            var a = Settle(whiteFirm, whiteHome, funds.Elm, elm);
            var b = Settle(industry, workers, funds.Forge, forge);
            var row = new Period(month, budget, funds, a, b);
            LedgerAudit.CrossCheck(row);
            var h1 = Protect(a.Homes.End);
            var h2 = Protect(b.Homes.End);
            (whiteFirm, industry, whiteHome, workers, budget) =
                (a.Settlement.End, b.Settlement.End, h1, h2, funds.End);
            return row;
        }
    }

    // Book.Debt 是数组，必须复制；保留家庭模块用来识别错组和错月的账本类型。
    private static HomeState Protect(HomeState x) => x with
    {
        Heavy = x.Heavy with { Debt = [.. x.Heavy.Debt] },
        Other = x.Other with { Debt = [.. x.Other.Debt] }
    };

    private TownRecord Settle(FirmState employer, HomeState prior, Directive instruction, Roster roster)
    {
        var output = FirmEngine.Produce(employer, instruction);
        if (output.Input.Roster != roster || output.Input.Policy != instruction)
            throw new InvalidOperationException("生产结果的名册或政策来源不一致。");
        var homes = HomeEngine.Close(prior, output.Input, scenario.Terms(roster.City, instruction.Month));
        var settlement = FirmEngine.Close(output, homes);
        var town = new TownRecord(output, homes, settlement);
        LedgerAudit.Town(town, prior, employer);
        return town;
    }

    public static History Run(Experiment scenario, int through = Horizon)
    {
        if (through is < 1 or > Horizon) throw new ArgumentOutOfRangeException(nameof(through));
        var session = new TwoCitySession(scenario);
        var log = ImmutableArray.CreateBuilder<Period>(through);
        for (int t = 1; t <= through; ++t) log.Add(session.Advance(t));
        return new(scenario, log.MoveToImmutable());
    }

    // 只导出已关账的只读观察值。重读历史不会向任何银行发付款指令。
    public static void Observe(Period row, IBankObserver observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        observer.Observe(row.Elm.BankNote);
        observer.Observe(row.Forge.BankNote);
    }
}
