using System.Collections.Immutable;
using Nolan.Core.Assembly;

namespace Nolan.Core.Winter.Politics;

public sealed record Voter(bool QualifiedOffice, bool ResidentRoll, bool MunicipalCouncillor)
{
    public bool CanElectCouncil(Act? votingAct, DateOnly date) =>
        QualifiedOffice || ResidentRoll && votingAct?.Motion == Motion.Franchise && votingAct.Applies(date);
    public bool CanStandForCouncil => QualifiedOffice;
    public bool CanVoteOnRecall => ResidentRoll;
    public bool CanServeInDistrict => MunicipalCouncillor || ResidentRoll;
}

/// <summary>地方权重按百分比保存，所有份额合计 100，不折算地方议员人数。</summary>
public sealed record Council
{
    public ImmutableDictionary<string, decimal> Shares { get; private init; }

    public Council(IReadOnlyDictionary<string, decimal> shares)
    {
        if (shares.Keys.Any(string.IsNullOrWhiteSpace) || shares.Values.Any(x => x < 0) || shares.Values.Sum() != 100m)
            throw new ArgumentException("The local shares must add up to 100 percent.");
        Shares = shares.ToImmutableDictionary(StringComparer.Ordinal);
    }

    public decimal Supporting(IEnumerable<string> organizations) =>
        organizations.Distinct(StringComparer.Ordinal).Sum(id => Shares[id]);

    public Council Redistribute(string formerParty, string recipient)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(recipient);
        if (formerParty == recipient)
            throw new ArgumentException("A disbanded party cannot receive shares.");
        if (!Shares.TryGetValue(formerParty, out var amount))
            return this;
        return this with { Shares = Shares.Remove(formerParty).SetItem(recipient, Shares.GetValueOrDefault(recipient) + amount) };
    }
}

public sealed record District(string Id, ImmutableArray<string> Cities, ImmutableArray<string> Seats);
public sealed record Slate(string Id, string District, ImmutableArray<Nominee> Nominees);

/// <summary>
/// 二十城同届，八区分开登记。名单输入已获当地候选人资格核验。统计各城市议会对同一版名单的批准。
/// 大选去留按切片约定，在全部八区完成登记后核对。开票、僵局和未登记名单均不直接换人。
/// </summary>
public sealed record GeneralElection
{
    public DateOnly PollDay { get; }
    public Chamber House { get; private init; }
    public ImmutableDictionary<string, District> Districts { get; }
    public ImmutableDictionary<string, Council> Councils { get; private init; }
    public ImmutableDictionary<string, Slate> Proposals { get; private init; } = ImmutableDictionary<string, Slate>.Empty;
    public ImmutableDictionary<string, string> Approvals { get; private init; } = ImmutableDictionary<string, string>.Empty;
    public ImmutableDictionary<string, DateOnly> Registered { get; private init; } = ImmutableDictionary<string, DateOnly>.Empty;
    public bool Final { get; private init; }

    public GeneralElection(DateOnly first, DateOnly pollDay, Chamber house,
        IEnumerable<District> districts, IReadOnlyDictionary<string, Council> results)
    {
        int years = pollDay.Year - first.Year;
        if (years < 0 || years % 4 != 0 || first.AddYears(years) != pollDay)
            throw new ArgumentException("This is not a regular election day.");
        PollDay = pollDay;
        House = house;
        Districts = districts.ToImmutableDictionary(d => d.Id);
        Councils = results.ToImmutableDictionary();
        var voters = Districts.Values.SelectMany(d => d.Cities).ToArray();
        var seats = Districts.Values.SelectMany(d => d.Seats).ToArray();
        var constituencies = house.Roster.Seats.Values.Where(s => s.Kind != SeatKind.NamedLife).Select(s => s.SeatId);
        if (Districts.Count != 8 || Districts.Values.Count(d => d.Cities.Length == 1) != 4 ||
            Districts.Values.Count(d => d.Cities.Length == 4) != 4 || Councils.Count != 20 ||
            !voters.ToHashSet().SetEquals(Councils.Keys) || seats.Length != seats.Distinct().Count() ||
            !seats.ToHashSet().SetEquals(constituencies))
            throw new ArgumentException("Invalid districts or municipal councils.");
        foreach (var district in Districts.Values)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(district.Id);
            int reserved = district.Seats.Count(s => house.Roster.Seats[s].Kind == SeatKind.Reserved);
            if (reserved != (district.Cities.Length == 4 ? 1 : 0))
                throw new ArgumentException("A joint district must name one guaranteed seat.");
        }
    }

    public GeneralElection Propose(Slate slate)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(slate.Id);
        var district = Districts[slate.District];
        if (Registered.ContainsKey(district.Id) || Proposals.ContainsKey(slate.Id) ||
            slate.Nominees.Length != district.Seats.Length ||
            !district.Seats.ToHashSet().SetEquals(slate.Nominees.Select(n => n.Seat)))
            throw new InvalidOperationException("No open district or incomplete list.");
        // 在不可变副本中预查同人复席、党籍和保障席等问题。实际交接仍须在登记时复核。
        House.Register(slate.Nominees);
        return this with { Proposals = Proposals.Add(slate.Id, slate) };
    }

    public GeneralElection Vote(string city, string proposal, IEnumerable<string> consenting)
    {
        var district = Districts[Proposals[proposal].District];
        if (!district.Cities.Contains(city) || Registered.ContainsKey(district.Id))
            throw new InvalidOperationException("This city cannot vote on the list.");
        var approvals = Approvals;
        if (Councils[city].Supporting(consenting) > 50m)
            approvals = approvals.SetItem(city, proposal);
        else if (Approvals.GetValueOrDefault(city) == proposal)
            approvals = approvals.Remove(city);
        return this with { Approvals = approvals };
    }

    public int ApprovedBy(string proposal) => Approvals.Values.Count(version => version == proposal);

    public bool Ready(string proposal)
    {
        var district = Districts[Proposals[proposal].District];
        return ApprovedBy(proposal) >= (district.Cities.Length == 1 ? 1 : 3);
    }

    public bool Deadlock(string districtId, DateOnly today, int dayLimit)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dayLimit);
        if (!Districts.ContainsKey(districtId))
            throw new ArgumentException("Unknown district.");
        return today >= PollDay.AddDays(dayLimit) && !Registered.ContainsKey(districtId) &&
            !Proposals.Values.Any(p => p.District == districtId && Ready(p.Id));
    }

    public GeneralElection Register(string proposal, DateOnly date)
    {
        var slate = Proposals[proposal];
        if (Registered.ContainsKey(slate.District) || !Ready(proposal) || date < PollDay ||
            Registered.Values.Any(d => d > date))
            throw new InvalidOperationException("Cannot register that list here.");
        if (slate.Nominees.Any(n => House.Vacancies.TryGetValue(n.Seat, out var v) &&
            (v.Reason == VacancyReason.CrownReform ? PollDay <= v.Since : date < v.ReplacementDate)))
            throw new InvalidOperationException("Replacement date not reached.");
        return this with
        {
            House = House.Register(slate.Nominees), Registered = Registered.Add(slate.District, date)
        };
    }

    /// <summary>提供当地承接派系。地方比例转移不会改变城市的思想分布。</summary>
    public GeneralElection Conclude(Func<string, string, string> transferTo,
        IEnumerable<Compact>? renewedCompacts = null)
    {
        if (Final || Registered.Count != Districts.Count)
            throw new InvalidOperationException("The election is not awaiting national settlement.");
        var house = House.FinalizeElection();
        var councils = Councils;
        foreach (var removed in house.Parties.Values.Where(p => p.History == PartyHistory.Eliminated))
        foreach (var city in Councils.Keys.Order(StringComparer.Ordinal))
        {
            if (!councils[city].Shares.ContainsKey(removed.Id))
                continue;
            var recipient = transferTo(city, removed.Id);
            if (house.Parties.TryGetValue(recipient, out var party) &&
                party.History is not (PartyHistory.Represented or PartyHistory.LocalOnly))
                throw new InvalidOperationException("Cannot transfer to an inactive party.");
            councils = councils.SetItem(city, councils[city].Redistribute(removed.Id, recipient));
        }
        foreach (var compact in renewedCompacts ?? house.Alliances.Values.Where(c => house.CountAlliance(c.Id) != 0))
            house = house.Reaffirm(compact, house.RoyalParty);
        return this with { House = house, Councils = councils, Final = true };
    }
}

/// <summary>十年重核只分 40 个人口席。四个保障席和具名席另计，重核结果次年适用。</summary>
public sealed record Reapportionment(int EffectiveYear, ImmutableDictionary<string, int> Shares)
{
    public static Reapportionment Count(int firstYear, int year, IReadOnlyDictionary<string, int> residents)
    {
        if (year < firstYear || (year - firstYear) % 10 != 0 || residents.Count != 8 ||
            residents.Keys.Any(string.IsNullOrWhiteSpace) || residents.Values.Any(n => n <= 0))
            throw new ArgumentException("Expected a decennial count in eight populated districts.");
        long total = residents.Values.Sum(n => (long)n);
        var shares = residents.ToDictionary(p => p.Key, p => (int)(40L * p.Value / total));
        int remainder = 40 - shares.Values.Sum();
        foreach (var district in residents.OrderByDescending(p => 40L * p.Value % total)
                     .ThenBy(p => p.Key, StringComparer.Ordinal).Take(remainder))
            shares[district.Key]++;
        return new(checked(year + 1), shares.ToImmutableDictionary());
    }
}
