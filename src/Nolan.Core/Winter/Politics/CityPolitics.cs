using System.Collections.Immutable;
using Nolan.Core.Chance;
using Nolan.Core.Statuses;

namespace Nolan.Core.Winter.Politics;

// 灰色人口在分母内，没有为其额外设立政党、理论或政治主张。
public enum PublicCurrent
{
    Unaligned, Monarchy, Liberal, Parliament, Democratic, Municipal, State, Reform, Socialist, Cooperative
}

public readonly record struct OpinionShift(PublicCurrent From, PublicCurrent To, decimal PercentagePoints);
public enum Dissemination { Public, UndergroundStory, LifeAndPolicy }
public sealed record OpinionEvent(string Id, DateOnly Date, Dissemination Source, ImmutableArray<OpinionShift> Shifts);

/// <summary>一城一组比例。公开传播限制不改变已持有的思想，也不清除居民此前的经历。</summary>
public sealed record CityOpinion
{
    public string City { get; }
    public ImmutableDictionary<PublicCurrent, decimal> Shares { get; private init; }
    public ImmutableHashSet<PublicCurrent> Restricted { get; private init; } = [];
    public ImmutableArray<OpinionEvent> History { get; private init; } = [];

    public CityOpinion(string city, IReadOnlyDictionary<PublicCurrent, decimal> shares)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(city);
        if (shares.Keys.Any(p => !Enum.IsDefined(p)) || shares.Values.Any(s => s < 0) || shares.Values.Sum() != 100m)
            throw new ArgumentException("Public opinion must add up to exactly 100 percent.");
        City = city;
        Shares = Enum.GetValues<PublicCurrent>().ToImmutableDictionary(c => c, c => shares.GetValueOrDefault(c));
    }

    public CityOpinion Restrict(PublicCurrent current, bool active)
    {
        if (!Enum.IsDefined(current) || current == PublicCurrent.Unaligned)
            throw new ArgumentException("No public ideology selected.");
        return this with { Restricted = active ? Restricted.Add(current) : Restricted.Remove(current) };
    }

    public CityOpinion Observe(OpinionEvent source)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source.Id);
        if (source.Shifts.IsDefault || !Enum.IsDefined(source.Source) ||
            !History.IsEmpty && source.Date < History[^1].Date || History.Any(e => e.Id == source.Id))
            throw new InvalidOperationException("Duplicate or invalid observation.");
        if (source.Source == Dissemination.LifeAndPolicy && History.Any(e => e.Source == source.Source &&
                e.Date.Year == source.Date.Year && e.Date.Month == source.Date.Month))
            throw new InvalidOperationException("Monthly opinion already settled.");
        var shares = Shares.ToBuilder();
        foreach (var (from, to, amount) in source.Shifts)
        {
            if (!Enum.IsDefined(from) || !Enum.IsDefined(to) || from == to || amount <= 0 || amount > shares[from])
                throw new ArgumentException("Invalid political shift.");
            if (source.Source == Dissemination.Public && Restricted.Contains(to))
                throw new InvalidOperationException("Public activity restricted.");
            shares[from] -= amount;
            shares[to] += amount;
        }
        if (shares.Values.Sum() != 100m)
            throw new InvalidOperationException("Political shares lost precision.");
        return this with { Shares = shares.ToImmutable(), History = History.Add(source) };
    }
}

/// <summary>立场从 -1 到 1。经济、政府支持度、劳工活动另作选情输入，不从思想比例反推。</summary>
public sealed record LocalTicket(string Faction, PublicCurrent Current, decimal GovernmentAlignment,
    decimal EventChange = 0m, decimal Intervention = 0m);
public sealed record LocalCampaign(decimal GovernmentSupport, decimal RealGrowth, bool LaborDispute,
    bool ExtraordinaryEvent, bool Enfranchised, bool CanIntervene);
public sealed record MunicipalResult(Council Council, decimal Volatility, ChanceSnapshot Random);

/// <summary>
/// 切片选情试算。沿用上届构成，用长期政治倾向、民生、剧情和合法干预修正，归一化后仍为地方百分比。
/// 同一大类被多党争取时在这些党之间分摊，不生成额外选民。
/// </summary>
public static class MunicipalPoll
{
    public static MunicipalResult Count(string electionId, CityOpinion residents, Council previous,
        ImmutableArray<LocalTicket> tickets, LocalCampaign environment, ChanceSnapshot random)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(electionId);
        if (tickets.IsDefaultOrEmpty || tickets.Length < 2 ||
            tickets.Select(t => t.Faction).Distinct().Count() != tickets.Length ||
            !previous.Shares.Keys.ToHashSet().IsSubsetOf(tickets.Select(t => t.Faction)) ||
            tickets.Any(t => string.IsNullOrWhiteSpace(t.Faction) || !Enum.IsDefined(t.Current) ||
                t.Current == PublicCurrent.Unaligned || t.GovernmentAlignment is < -1 or > 1) ||
            environment.GovernmentSupport is < 0 or > 100)
            throw new ArgumentException("Invalid municipal poll.");
        if (!environment.CanIntervene && tickets.Any(t => t.Intervention != 0))
            throw new InvalidOperationException("No electoral intervention authority.");

        decimal residentWeight = environment.Enfranchised ? .40m : .08m;
        var represented = tickets.GroupBy(t => t.Current).ToDictionary(g => g.Key, g => g.Count());
        decimal representedShare = represented.Keys.Sum(c => residents.Shares[c]);
        decimal policy = (environment.GovernmentSupport - 50) * .1m + Math.Clamp(environment.RealGrowth * 20m, -5m, 5m);
        decimal Prior(LocalTicket t) => previous.Shares.GetValueOrDefault(t.Faction);
        var preliminary = tickets.ToDictionary(t => t.Faction, t =>
        {
            decimal interest = residents.Shares[t.Current] / represented[t.Current] + (100m - representedShare) * Prior(t) / 100m;
            return Math.Max(0m, Prior(t) * (1 - residentWeight) + interest * residentWeight +
                t.GovernmentAlignment * policy + t.EventChange + t.Intervention);
        });
        var leading = preliminary.Values.OrderDescending().Take(2).ToArray();
        decimal volatility = .25m;
        if (leading[0] - leading[1] < 5m)
            volatility += 1m;
        if (environment.RealGrowth < 0)
            volatility += .75m;
        if (environment.LaborDispute)
            volatility += .75m;
        if (environment.ExtraordinaryEvent)
            volatility += 1m;

        var draws = ChanceSession.RestoreForReplay(random);
        var weights = new Dictionary<string, decimal>(StringComparer.Ordinal);
        foreach (string faction in preliminary.Keys.Order(StringComparer.Ordinal))
        {
            var key = new ChanceId(electionId, $"{residents.City.Length}/{residents.City}/{faction}");
            draws.TryResolve(key, 50m, out var result);
            weights[faction] = Math.Max(0m, preliminary[faction] + (result.Succeeded ? volatility : -volatility));
        }
        decimal total = weights.Values.Sum();
        if (total == 0)
            throw new InvalidOperationException("No eligible local support.");
        var shares = weights.ToDictionary(p => p.Key, p => decimal.Round(p.Value * 100m / total, 4, MidpointRounding.ToEven));
        var strongest = weights.OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal).First().Key;
        shares[strongest] += 100m - shares.Values.Sum();
        return new(new(shares), volatility, draws.Capture());
    }
}

/// <summary>
/// 经济模块判定是否符合转段条件。这里只变更当前国家概览里的同一枚徽记，不发变化消息、国策奖励或月报。
/// </summary>
public sealed record ProsperitySpirit
{
    private const string Nation = "national", Id = "prosperity";
    private StatusSnapshot State { get; init; } = new StatusSession([new(Id, "economy")]).Capture();
    public StatusEffect? Current => StatusSession.Restore(State).Query(Nation).SingleOrDefault();

    public ProsperitySpirit Observe(long minute, bool goldenCompleted, bool prosperityActive, bool gilded)
    {
        var session = StatusSession.Restore(State);
        session.AdvanceTo(minute);
        var key = new StatusKey(Nation, Id, PolicyIds.Prosperity);
        if (!goldenCompleted || !prosperityActive)
            session.Remove(key);
        else
            session.Apply(new(key, [new(gilded ? "镀金的时代" : "黄金年代")], Preexisting: true));
        return this with { State = session.Capture() };
    }
}
