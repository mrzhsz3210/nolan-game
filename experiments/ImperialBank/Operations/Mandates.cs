using System.Collections.Immutable;
using Nolan.Core.Finance;

namespace BankOperations;

internal enum Instrument { Rate, Budget, Term, Notes, Reserve, Year, Repay, Transfer }
internal enum Petition { None, Credit, Necessities, Renewal, Story }

/// <summary>利率用基点，准备金用百分数，国债用月，票券目标每档五万，预算每份二千五百洛朗。</summary>
internal sealed record Policy(int Rate = 300, int Freight = 2, int Relief = 2, int Term = 24,
    int Notes = 0, int Reserve = 17, int Year = 6, int Repay = 0)
{
    public decimal RateRatio => Rate / 10000m;
    public const int Unit = 2500, NoteUnit = 50000;
    public Policy Set(Change item)
    {
        int value = item.Value;
        if (item.Tool != Instrument.Budget && item.Other != 0) throw new InvalidOperationException("指令多出一项。");
        return item.Tool switch
        {
            Instrument.Rate when value is >= 100 and <= 800 && value % 50 == 0 => this with { Rate = value },
            Instrument.Term when value is 6 or 24 or 60 => this with { Term = value },
            Instrument.Notes when value is >= 0 and <= 6 => this with { Notes = value },
            Instrument.Reserve when value is 15 or 17 or 19 or 22 or 25 or 27 => this with { Reserve = value },
            Instrument.Year when value is 4 or 6 or 8 => this with { Year = value },
            Instrument.Repay when value is 0 or 25 or 50 or 75 or 100 => this with { Repay = value },
            Instrument.Transfer when value is >= 1 and <= 5 => this,
            Instrument.Budget when value is >= 0 and <= 8 && item.Other >= 0 && item.Other <= 8 - value =>
                this with { Freight = value, Relief = item.Other },
            _ => throw new InvalidOperationException("本次安排超出授权范围。")
        };
    }

    public Policy WithinBudget()
    {
        if (Freight + Relief <= Year) return this;
        // 新授权缩小时不清空旧约，不预支。按原侧重在本期新授权内折算整份。
        var freight = (int)decimal.Round(Year * (decimal)Freight / (Freight + Relief), MidpointRounding.ToEven);
        return this with { Freight = freight, Relief = Year - freight };
    }
}

internal sealed record Change(Instrument Tool, int Value, int Other = 0);
internal sealed record Signed(Change Request, int Filed, int Due, int LockedAfter);
internal sealed record Mandates(Policy Current, ImmutableArray<Signed> Queue)
{
    public static Mandates Initial => new(new(), []);
    internal const int NoteLaw = 19;
    public static int Start(Instrument tool, int month) => tool switch
    {
        Instrument.Notes => Math.Max(NoteLaw, (month + 2) / 3 * 3 + 1),
        Instrument.Reserve => (month + 2) / 3 * 3 + 1,
        // 十月底为本轮最后送案日。十一月审议，次年元旦按生效预算执行。
        Instrument.Year => ((month - 1) / 12 + (month % 12 is 11 or 0 ? 2 : 1)) * 12 + 1,
        _ => month + 1
    };

    public Mandates Submit(int month, IEnumerable<Change> changes)
    {
        var bundle = changes.ToArray();
        if (bundle.Length == 0 || bundle.Select(c => c.Tool).Distinct().Count() != bundle.Length)
            throw new InvalidOperationException("同一项只提交一份。");
        var queue = Queue.ToList();
        var latest = Current;
        foreach (var change in bundle)
        {
            var due = Start(change.Tool, month);
            if (due > 72) throw new InvalidOperationException("本次经营期内已没有可生效的时点。");
            latest = latest.Set(change);
            queue.RemoveAll(x => x.Request.Tool == change.Tool && x.Due == due && month < x.LockedAfter);
            queue.Add(new(change, month, due, change.Tool == Instrument.Year ? due - 2 : due));
        }
        var retained = new Mandates(Current, [.. queue.OrderBy(x => x.Due).ThenBy(x => x.Request.Tool)]);
        var next = retained.ActiveAt(month + 1);
        if (bundle.Any(x => x.Tool == Instrument.Budget) && next.Freight + next.Relief > next.Year)
            throw new InvalidOperationException("两项合计超过下月可用份数。需另行取得年度授权。");
        if (retained.Queue.SequenceEqual(Queue)) throw new InvalidOperationException("这份安排已经登记。");
        return retained;
    }

    public Mandates Withdraw(Instrument tool, int month)
    {
        var next = Queue.RemoveAll(x => x.Request.Tool == tool && month < x.LockedAfter);
        if (next.Length == Queue.Length) throw new InvalidOperationException("本项已经生效或议会已通过。");
        return this with { Queue = next };
    }

    public Policy ActiveAt(int period) => Queue.Where(s => s.Due <= period)
        .Aggregate(Current, (p, s) => p.Set(s.Request));

    public Mandates Advance(int period, FinanceMode mode)
    {
        var active = ActiveAt(period).WithinBudget();
        if (mode != FinanceMode.Manual)
        {
            // 代办接手以后的新合同，已签旧约留在原账。票券与监管仍只在季初调整。
            active = active with { Rate = mode == FinanceMode.Managed ? 200 : 300, Freight = 2, Relief = 2, Term = 24, Repay = 0 };
            if (period % 3 == 1) active = active with { Reserve = mode == FinanceMode.Managed ? 15 : 17, Notes = 0 };
        }
        return new(active.WithinBudget(), Queue.RemoveAll(x => x.Due <= period));
    }
}

internal sealed record Arrangement(Petition Kind, int Choice, int Until);
internal sealed record Advice(ImmutableArray<Arrangement> Choices)
{
    internal static Advice Empty => new([]);
    public Arrangement? At(Petition key, int period) =>
        Choices.LastOrDefault(x => x.Kind == key && x.Until >= period);
    public Policy Resolve(Policy active, int period)
    {
        if (At(Petition.Necessities, period) is { } stores)
            active = stores.Choice == 0 ? active with { Freight = active.Year - 1, Relief = 1 } :
                active with { Freight = 1, Relief = active.Year - 1 };
        if (At(Petition.Renewal, period) is { } debt)
            active = active with { Term = debt.Choice == 0 ? 60 : 6 };
        if (At(Petition.Credit, period) is { } support)
            active = active with { Rate = support.Choice == 0 ? 200 : 250 };
        if (At(Petition.Story, period) is { } priority)
            active = priority.Choice == 0 ? active with { Freight = 0, Relief = active.Year } :
                active with { Freight = active.Year, Relief = 0 };
        return active;
    }
}
