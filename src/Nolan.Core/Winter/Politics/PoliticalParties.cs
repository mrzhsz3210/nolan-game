using System.Collections.Immutable;
using Nolan.Core.Assembly;
using Nolan.Core.Chance;

namespace Nolan.Core.Winter.Politics;

public enum VacancyReason { Prohibition, CrownReform }

public sealed record Vacancy(VacancyReason Reason, DateOnly Since, DateOnly? ReplacementDate);
public sealed record Nominee(string Seat, Deputy Deputy);
public sealed record Reorganization(Chamber House, ChanceSnapshot Random, int Percentage, int Retained);

public sealed partial record Chamber
{
    public string? RoyalParty { get; private init; }
    public ImmutableDictionary<string, Vacancy> Vacancies { get; private init; } = ImmutableDictionary<string, Vacancy>.Empty;

    public Chamber ChangeConviction(string member, string conviction, bool storyEvent)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(conviction);
        if (!storyEvent)
            throw new InvalidOperationException("A deputy's conviction changes only by a scripted event.");
        return this with { Deputies = Deputies.SetItem(member, Deputies[member] with { Conviction = conviction }) };
    }

    public Chamber ChangeAlliance(string party, string? alliance)
    {
        var entry = Parties[party];
        if (entry.History != PartyHistory.Represented || (alliance != null &&
            (!Alliances.ContainsKey(alliance) || entry.Alliance != null)))
            throw new InvalidOperationException("Cannot join this alliance.");
        return this with { Parties = Parties.SetItem(party, entry with { Alliance = alliance }) };
    }

    public Chamber Reaffirm(Compact compact, string? emperorParty = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(compact.Leader);
        if (!Alliances.ContainsKey(compact.Id) || CountAlliance(compact.Id) == 0 ||
            compact.Positions.Any(string.IsNullOrWhiteSpace))
            throw new InvalidOperationException("Cannot reaffirm this compact.");
        if (compact.Leader == "emperor" &&
            (emperorParty == null || emperorParty != RoyalParty || Parties[emperorParty].Alliance != compact.Id ||
             CountParty(emperorParty) == 0))
            throw new InvalidOperationException("The emperor needs his own member party.");
        return this with { Alliances = Alliances.SetItem(compact.Id, compact) };
    }

    public Chamber Split(string party, string newParty, IEnumerable<string> convictions)
    {
        var departing = convictions.ToImmutableHashSet(StringComparer.Ordinal);
        var members = Deputies.Values.Where(d => d.Party == party && departing.Contains(d.Conviction)).ToArray();
        if (Parties[newParty].History != PartyHistory.Planned || members.Length == 0 || members.Length >= CountParty(party))
            throw new InvalidOperationException("A split needs two represented groups and a predefined successor.");
        var membersAfter = Deputies.SetItems(members.Select(d => KeyValuePair.Create(d.Id, d with { Party = newParty })));
        var child = Parties[newParty] with { History = PartyHistory.Represented, Alliance = null };
        return this with
        {
            Deputies = membersAfter,
            Parties = Parties.SetItem(newParty, child),
            Support = PassGuarantees([party], newParty, keepOriginal: true)
        };
    }

    public Chamber Merge(string first, string second, string successor, bool scripted)
    {
        if (!scripted || first == second || CountParty(first) == 0 || CountParty(second) == 0 ||
            Parties[successor].History != PartyHistory.Planned)
            throw new InvalidOperationException("Merger is not scheduled.");
        var partyList = Parties;
        foreach (var id in new[] { first, second })
            partyList = partyList.SetItem(id, Parties[id] with { History = PartyHistory.Dissolved, Alliance = null });
        var joined = Deputies.Values.Where(d => d.Party == first || d.Party == second);
        return this with
        {
            Deputies = Deputies.SetItems(joined.Select(d => KeyValuePair.Create(d.Id, d with { Party = successor }))),
            Parties = partyList.SetItem(successor, partyList[successor] with { History = PartyHistory.Represented }),
            Support = PassGuarantees([first, second], successor, keepOriginal: false)
        };
    }

    private ImmutableDictionary<string, ImmutableHashSet<Speaker>> PassGuarantees(
        string[] sources, string successor, bool keepOriginal)
    {
        var original = sources.Select(id => new Speaker(id)).ToArray();
        var result = Support;
        foreach (var (bill, speakers) in Support)
            if (speakers.Overlaps(original))
                result = result.SetItem(bill, (keepOriginal ? speakers : speakers.Except(original)).Add(new(successor)));
        return result;
    }

    internal Chamber RemoveParty(string id, DateOnly date, DateOnly nominationsOpen)
    {
        if (Parties[id].History is not (PartyHistory.LocalOnly or PartyHistory.Represented) || nominationsOpen <= date)
            throw new InvalidOperationException("Not a legal prohibition.");
        var next = this;
        foreach (var member in Deputies.Values.Where(d => d.Party == id))
            next = next.Remove(member.Id, new(VacancyReason.Prohibition, date, nominationsOpen));
        return next with
        {
            Parties = next.Parties.SetItem(id, Parties[id] with { History = PartyHistory.Prohibited, Alliance = null })
        };
    }

    private Chamber Remove(string member, Vacancy reason)
    {
        var old = Roster.Seats.Values.Single(s => s.MemberId == member);
        return this with
        {
            Roster = Roster.RemoveMember(member),
            Deputies = Deputies.Remove(member),
            Vacancies = old.Kind == SeatKind.NamedLife ? Vacancies : Vacancies.Add(old.SeatId, reason)
        };
    }

    public Chamber ReplaceVacancy(Nominee nominee, DateOnly date, bool districtApproved)
    {
        var vacancy = Vacancies[nominee.Seat];
        if (!districtApproved || vacancy.ReplacementDate is not { } allowed || date < allowed)
            throw new InvalidOperationException("This seat cannot be filled until the appropriate registration.");
        return Register([nominee]);
    }

    internal Chamber Register(ImmutableArray<Nominee> slate)
    {
        var roster = Roster.Register(slate.Select(n => new SeatRegistration(n.Seat, n.Deputy.Id)));
        var outgoing = slate.Select(n => Roster.Seats[n.Seat].MemberId).OfType<string>().ToArray();
        var deputies = Deputies.RemoveRange(outgoing);
        var parties = Parties;
        foreach (var candidate in slate)
        {
            var deputy = candidate.Deputy;
            ArgumentException.ThrowIfNullOrWhiteSpace(deputy.Conviction);
            if (deputy.Party != null)
            {
                var party = parties[deputy.Party];
                if (party.History is not (PartyHistory.LocalOnly or PartyHistory.Represented))
                    throw new InvalidOperationException("Ineligible organization.");
                parties = parties.SetItem(party.Id, party with { History = PartyHistory.Represented });
            }
            if (Deputies.TryGetValue(deputy.Id, out var prior) && prior.Conviction != deputy.Conviction)
                throw new InvalidOperationException("Election cannot rewrite political conviction.");
            deputies = deputies.Add(deputy.Id, deputy);
        }
        var lost = outgoing.Where(id => !deputies.TryGetValue(id, out var current) || current.Party != null)
            .Select(id => new Speaker(id, true)).ToArray();
        return this with
        {
            Roster = roster, Deputies = deputies, Parties = parties,
            Support = Support.ToImmutableDictionary(p => p.Key, p => p.Value.Except(lost)),
            Vacancies = Vacancies.RemoveRange(slate.Select(n => n.Seat))
        };
    }

    internal Chamber FinalizeElection()
    {
        var parties = Parties;
        foreach (var p in Parties.Values.Where(p => p.History == PartyHistory.Represented && CountParty(p.Id) == 0))
            parties = parties.SetItem(p.Id, p with { History = PartyHistory.Eliminated, Alliance = null });
        return this with { Parties = parties };
    }

    public static int RetentionCount(int incumbentCount, int percent)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(incumbentCount);
        if (percent is < 60 or > 80)
            throw new ArgumentOutOfRangeException(nameof(percent));
        return (int)decimal.Ceiling(incumbentCount * (decimal)percent / 100m);
    }

    /// <summary>依次在尚余的整数比例中等可能抽一个。实际名单按剧本给出的留任优先序和转党去向处理。</summary>
    internal Reorganization Reorganize(string party, string successor, DateOnly date,
        ChanceSnapshot random, ImmutableArray<string> retentionOrder, IReadOnlyDictionary<string, string> transfers)
    {
        var incumbent = Deputies.Values.Where(d => d.Party == party).Select(d => d.Id).ToHashSet();
        if (Parties[successor].History != PartyHistory.Planned || incumbent.Count != retentionOrder.Length ||
            !incumbent.SetEquals(retentionOrder))
            throw new InvalidOperationException("Invalid founding list.");
        var draws = ChanceSession.RestoreForReplay(random);
        int percent = 60;
        for (; percent < 80; percent++)
        {
            draws.TryResolve(new(successor, $"retain/{percent}"), 100m / (81 - percent), out var draw);
            if (draw.Succeeded)
                break;
        }
        int kept = RetentionCount(incumbent.Count, percent);
        var next = this;
        for (int i = 0; i < retentionOrder.Length; i++)
        {
            var id = retentionOrder[i];
            string? target = i < kept ? successor : transfers.GetValueOrDefault(id);
            if (target == null)
                next = next.Remove(id, new(VacancyReason.CrownReform, date, null));
            else
            {
                if (i >= kept && (target == party || Parties[target].History != PartyHistory.Represented))
                    throw new InvalidOperationException("Not a valid transfer.");
                next = next with { Deputies = next.Deputies.SetItem(id, Deputies[id] with { Party = target }) };
            }
        }
        var organized = next with
        {
            RoyalParty = successor,
            Parties = Parties.SetItem(party, Parties[party] with { History = PartyHistory.Dissolved, Alliance = null })
                .SetItem(successor, Parties[successor] with
                    { History = kept > 0 ? PartyHistory.Represented : PartyHistory.LocalOnly }),
            Support = PassGuarantees([party], successor, keepOriginal: false)
        };
        return new(organized, draws.Capture(), percent, kept);
    }
}
