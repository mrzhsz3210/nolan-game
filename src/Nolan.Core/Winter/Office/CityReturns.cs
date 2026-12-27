using System.Collections.Immutable;
using Nolan.Core.Finance;

namespace Nolan.Core.Winter.Office;

public enum LocalConduct { Comply, Stall, Selective, Withhold, Misstate, Refuse }
public enum ReturnStage { Pending, Reported, Refused, Corrected }

/// <summary>同一事项的逐城协办材料。辖区有自己的实际情况和报送口径，不能相互覆盖。</summary>
public sealed record ReturnOrder(string Id, string City, long WorkMinutes, int Eligible, int Delivered,
    int Listed, Ministry? Partner = null, LocalConduct Conduct = LocalConduct.Comply, long Delay = 0,
    int? ClaimedPaid = null);

public sealed record RollStatement(int Denominator, int Paid, long Minute)
{
    public decimal? Coverage => Denominator == 0 ? null : decimal.Round(100m * Paid / Denominator, 1);
}

/// <summary>只有已到达的材料可见。预估取文字等级的整段区间，不能从工期提示直接还原效率。</summary>
public sealed record ReturnView(string Id, string City, ReturnStage Stage, string CityStatus,
    string? PartnerStatus, long Earliest, long Latest, RollStatement? Report, RollStatement? Correction);

public sealed partial class AdministrativeDesk
{
    private sealed record Response(ReturnOrder Order, long Earliest, long Latest, decimal Work = 0,
        long? Sent = null, long? Received = null, RollStatement? Correction = null);
    private ImmutableDictionary<string, Response> _returns = ImmutableDictionary<string, Response>.Empty;

    /// <summary>协助提供材料不额外占槽。重大普查本身仍由牵头部在树上独立受理。</summary>
    public bool RequestReturn(ReturnOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);
        if (!Mandate.Holds(Power.Peruse) || string.IsNullOrWhiteSpace(order.Id) ||
            string.IsNullOrWhiteSpace(order.City) || _returns.ContainsKey(order.Id) || !_local.ContainsKey(order.City) ||
            order.Partner is { } ministry && !_speeds.ContainsKey(ministry) ||
            !Enum.IsDefined(order.Conduct) || order.WorkMinutes <= 0 || order.Delay < 0 ||
            order.Eligible < 0 || order.Delivered < 0 || order.Delivered > order.Eligible ||
            order.Listed < 0 || order.Listed > order.Eligible ||
            order.ClaimedPaid is < 0 || (order.ClaimedPaid ?? order.Delivered) > order.Listed ||
            (order.Conduct == LocalConduct.Misstate) != order.ClaimedPaid.HasValue ||
            order.Conduct == LocalConduct.Selective && order.Listed >= order.Eligible ||
            (order.Conduct == LocalConduct.Stall) != (order.Delay > 0)) return false;
        if (order.WorkMinutes > (long.MaxValue - Minute - order.Delay) / 4) return false;
        var (low, high) = Band(_local[order.City]);
        if (order.Partner is { } partner)
        {
            var rates = Band(Speed(partner));
            low = (low + rates.Low) / 2;
            high = (high + rates.High) / 2;
        }
        long earliest = Minute + (long)decimal.Ceiling(100m * order.WorkMinutes / high);
        long latest = Minute + (long)decimal.Ceiling(100m * order.WorkMinutes / low);
        _returns = _returns.Add(order.Id, new(order, earliest, latest));
        return true;
    }

    private static (decimal Low, decimal High) Band(decimal rate) => rate switch
    {
        < 70 => (25, 70), < 95 => (70, 95), < 115 => (95, 115), _ => (115, 175)
    };

    private ImmutableDictionary<string, Response> AdvanceReturns(long minute)
    {
        var future = _returns;
        foreach (var (id, source) in _returns)
        {
            var item = source.Order;
            if (source.Sent.HasValue || item.Conduct == LocalConduct.Withhold) continue;
            decimal rate = _local[item.City];
            if (item.Partner is { } department) rate = (rate + Speed(department)) / 2;
            var work = source.Work + (minute - Minute) * rate / 100;
            if (work < item.WorkMinutes)
                future = future.SetItem(id, source with { Work = work });
            else
            {
                long sent = checked(Minute + (long)decimal.Ceiling((item.WorkMinutes - source.Work) * 100 / rate)
                    + item.Delay);
                future = future.SetItem(id, source with { Work = item.WorkMinutes, Sent = sent });
            }
        }
        return Deliver(future, minute);
    }

    private ImmutableDictionary<string, Response> Deliver(ImmutableDictionary<string, Response> queue, long minute)
    {
        if (!Mandate.Holds(Power.Peruse)) return queue;
        var next = queue;
        foreach (var (id, source) in queue)
            if (source.Received == null && source.Sent is long sent && sent <= minute)
                next = next.SetItem(id, source with { Received = Math.Max(Minute, sent) });
        return next;
    }

    public ReturnView? ViewReturn(string id)
    {
        if (!_returns.TryGetValue(id, out var source)) return null;
        var item = source.Order;
        bool arrived = source.Received <= Minute;
        bool refused = arrived && item.Conduct == LocalConduct.Refuse;
        var stage = source.Correction != null ? ReturnStage.Corrected : !arrived ? ReturnStage.Pending :
            refused ? ReturnStage.Refused : ReturnStage.Reported;
        var report = !arrived || refused ? null :
            new RollStatement(item.Listed, item.ClaimedPaid ?? item.Delivered, source.Received!.Value);
        bool allowed = Mandate.Holds(Power.Peruse);
        return new(id, item.City, stage, allowed ? LocalStatus(item.City) : "未获现况",
            allowed && item.Partner is { } department ? DepartmentStatus(department) : null,
            source.Earliest, source.Latest, report, source.Correction);
    }

    public bool Correct(string id, RecordSource acquired)
    {
        if (!Mandate.Holds(Power.Peruse) || !_returns.TryGetValue(id, out var source) ||
            source.Correction != null || !acquired.HasFlag(RecordSource.Census) ||
            (acquired & (RecordSource.Visit | RecordSource.PayeeTrace)) == 0) return false;
        var amendment = new RollStatement(source.Order.Eligible, source.Order.Delivered, Minute);
        _returns = _returns.SetItem(id, source with { Correction = amendment });
        return true;
    }

    /// <summary>确定性工作能力和实际开支的试算，只供模拟结算。未收金额不能当成另一次拨款。</summary>
    public (decimal Received, decimal Expense) Collect(string city, decimal demand, decimal normalCapacity,
        decimal perUnitExpense)
    {
        Money.Require(demand, nameof(demand));
        Money.Require(normalCapacity, nameof(normalCapacity));
        Money.Require(perUnitExpense, nameof(perUnitExpense));
        decimal rate = _local[city] / 100;
        decimal received = decimal.Round(Math.Min(demand, normalCapacity * rate), 2);
        decimal cost = decimal.Round(received * perUnitExpense / rate, 2);
        return (received, Money.Require(cost, nameof(perUnitExpense)));
    }
}
