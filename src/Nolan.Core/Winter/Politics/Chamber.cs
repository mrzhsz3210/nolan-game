using System.Collections.Immutable;
using Nolan.Core.Assembly;
using Nolan.Core.Chance;

namespace Nolan.Core.Winter.Politics;

public enum Ballot { Yes, No, Abstain }
public enum DivisionResult { NoQuorum, AllAbstained, Tie, FoundingDispute, Accepted, Defeated }
public enum PartyHistory { Planned, LocalOnly, Represented, Eliminated, Dissolved, Prohibited }

/// <summary>党团和独立议员使用不同的命名空间。联盟只能代表盟约覆盖的主张。</summary>
public readonly record struct Speaker(string Id, bool Independent = false);
public sealed record Deputy(string Id, string? Party, string Conviction)
{
    public Speaker Voice => Party == null ? new(Id, true) : new(Party);
}

public sealed record PoliticalParty(string Id, PartyHistory History, string? Alliance = null, int Trust = 0);
public sealed record Compact(string Id, string Leader, ImmutableHashSet<string> Positions);
public sealed record SeatVote(string MemberId, string? Party, Ballot Choice, bool Confirmed);
public sealed record Division(string CaseId, string Version, AssemblyMatter Matter, AssemblyAttendance Attendance,
    ImmutableArray<SeatVote> Votes, DivisionResult Result, bool? CastingVote = null)
{
    public int Yes => Votes.Count(v => v.Choice == Ballot.Yes);
    public int No => Votes.Count(v => v.Choice == Ballot.No);
    public int Abstain => Votes.Count(v => v.Choice == Ballot.Abstain);

    public Division DecideTie(bool support)
    {
        if (Result != DivisionResult.Tie)
            throw new InvalidOperationException("No ordinary casting vote.");
        return this with
        {
            CastingVote = support, Result = support ? DivisionResult.Accepted : DivisionResult.Defeated
        };
    }
}

/// <summary>议事录保存当时的名册与逐人表决。保证票跟议案走，议员出席以本次登记为准。</summary>
public sealed partial record Chamber
{
    public AssemblyRoster Roster { get; private init; }
    public ImmutableDictionary<string, Deputy> Deputies { get; private init; }
    public ImmutableDictionary<string, PoliticalParty> Parties { get; private init; }
    public ImmutableDictionary<string, Compact> Alliances { get; private init; }
    private ImmutableDictionary<string, ImmutableHashSet<Speaker>> Support { get; init; } =
        ImmutableDictionary<string, ImmutableHashSet<Speaker>>.Empty;

    public Chamber(AssemblyRoster roster, IEnumerable<Deputy> deputies, IEnumerable<PoliticalParty> parties,
        IEnumerable<Compact>? alliances = null)
    {
        Roster = roster ?? throw new ArgumentNullException(nameof(roster));
        Deputies = deputies.ToImmutableDictionary(d => d.Id, StringComparer.Ordinal);
        Parties = parties.ToImmutableDictionary(p => p.Id, StringComparer.Ordinal);
        Alliances = (alliances ?? []).ToImmutableDictionary(a => a.Id, StringComparer.Ordinal);
        if (Deputies.Count != roster.IncumbentCount)
            throw new ArgumentException("An incumbent is missing from the party register.");
        roster.CheckAttendance(Deputies.Keys);
        foreach (var party in Parties.Values)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(party.Id);
            if (!Enum.IsDefined(party.History) || (party.Alliance != null &&
                (!Alliances.ContainsKey(party.Alliance) || party.History != PartyHistory.Represented)))
                throw new ArgumentException("Invalid party or alliance membership.");
        }
        foreach (var d in Deputies.Values)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(d.Conviction);
            if (d.Party != null && Parties[d.Party].History != PartyHistory.Represented)
                throw new ArgumentException("A deputy cannot belong to an inactive party.");
        }
        foreach (var alliance in Alliances.Values)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(alliance.Id);
            ArgumentException.ThrowIfNullOrWhiteSpace(alliance.Leader);
            if (!Parties.Values.Any(p => p.Alliance == alliance.Id) || alliance.Positions.Any(string.IsNullOrWhiteSpace))
                throw new ArgumentException("Missing alliance members or terms.");
        }
    }

    public int CountParty(string id) => Deputies.Values.Count(d => d.Party == id);
    public int CountAlliance(string id) => Deputies.Values.Count(d => d.Party != null && Parties[d.Party].Alliance == id);

    public Chamber AdjustTrust(string party, int change)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(party);
        if (CountParty(party) == 0)
            throw new InvalidOperationException("National negotiations require a sitting party.");
        var entry = Parties[party];
        return this with { Parties = Parties.SetItem(party, entry with { Trust = checked(entry.Trust + change) }) };
    }

    public bool IsConfirmed(string caseId, Speaker speaker) =>
        Support.TryGetValue(caseId, out var pledges) && pledges.Contains(speaker);

    public int ConfirmedSeats(string caseId) => Deputies.Values.Count(d => IsConfirmed(caseId, d.Voice));

    private void CheckVoice(string caseId, Speaker speaker)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
        ArgumentException.ThrowIfNullOrWhiteSpace(speaker.Id);
        if (!Deputies.Values.Any(d => d.Voice == speaker))
            throw new InvalidOperationException("No sitting member represented.");
    }

    public Chamber Confirm(string caseId, Speaker speaker)
    {
        CheckVoice(caseId, speaker);
        var commitments = Support.GetValueOrDefault(caseId, []);
        return this with { Support = Support.SetItem(caseId, commitments.Add(speaker)) };
    }

    public Chamber ConfirmAlliance(string caseId, string alliance, IEnumerable<string> positions)
    {
        var terms = positions.ToImmutableHashSet(StringComparer.Ordinal);
        if (terms.Count == 0 || !terms.IsSubsetOf(Alliances[alliance].Positions))
            throw new InvalidOperationException("The leader cannot commit members on this proposal.");
        var signatories = Deputies.Values
            .Where(d => d.Party != null && Parties[d.Party].Alliance == alliance)
            .Select(d => d.Voice).Distinct().ToArray();
        if (signatories.Length == 0)
            throw new InvalidOperationException("No alliance deputies in office.");
        return signatories.Aggregate(this, (chamber, voice) => chamber.Confirm(caseId, voice));
    }

    /// <summary>向玩家只投影文字。概率是由议题、当事政党信任和处境折算的模拟输入。</summary>
    public ChancePreview PreviewTalk(string caseId, Speaker target, LobbyTerms terms)
    {
        CheckVoice(caseId, target);
        return terms.Scale.Preview(TalkOdds(target, terms));
    }

    private decimal TalkOdds(Speaker voice, LobbyTerms terms)
    {
        int trust = voice.Independent ? 0 : Parties[voice.Id].Trust;
        return Math.Clamp(terms.BasePercent + trust * terms.PercentPerTrust, 0m, 100m);
    }

    public Negotiation Persuade(string caseId, Speaker target, LobbyTerms terms, ChanceSnapshot snapshot,
        PolicyProgram program)
    {
        CheckVoice(caseId, target);
        if (IsConfirmed(caseId, target))
            return new(this, snapshot, program, true);
        var random = ChanceSession.RestoreForReplay(snapshot);
        ArgumentException.ThrowIfNullOrWhiteSpace(terms.SubmissionId);
        var id = new ChanceId(caseId, $"{terms.SubmissionId.Length}/{terms.SubmissionId}/" +
            (target.Independent ? "independent/" : "party/") + target.Id);
        bool fresh = random.TryResolve(id, TalkOdds(target, terms), out var result);
        var next = fresh ? program.Spend(terms.Cost) : program;
        return new(result.Succeeded ? Confirm(caseId, target) : this, random.Capture(), next, result.Succeeded);
    }

    public Chamber CloseCase(string caseId) => this with { Support = Support.Remove(caseId) };

    public Division Divide(string caseId, string version, AssemblyMatter matter, IEnumerable<string> present,
        IReadOnlyDictionary<Speaker, Ballot> instructions, bool founding = false, bool usePledges = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        var attendance = Roster.CheckAttendance(present);
        if (!attendance.HasQuorum(matter))
            return new(caseId, version, matter, attendance, [], DivisionResult.NoQuorum);
        var votes = ImmutableArray.CreateBuilder<SeatVote>(attendance.PresentCount);
        foreach (var member in attendance.MemberIds.Order(StringComparer.Ordinal))
        {
            var deputy = Deputies[member];
            bool confirmed = usePledges && IsConfirmed(caseId, deputy.Voice);
            Ballot choice = confirmed ? Ballot.Yes : instructions[deputy.Voice];
            if (!Enum.IsDefined(choice))
                throw new ArgumentOutOfRangeException(nameof(instructions));
            votes.Add(new(member, deputy.Party, choice, confirmed));
        }
        int yes = votes.Count(v => v.Choice == Ballot.Yes);
        int no = votes.Count(v => v.Choice == Ballot.No);
        var result = yes > no ? DivisionResult.Accepted :
            no > yes ? DivisionResult.Defeated :
            yes == 0 ? DivisionResult.AllAbstained :
            founding ? DivisionResult.FoundingDispute : DivisionResult.Tie;
        return new(caseId, version, matter, attendance, votes.MoveToImmutable(), result);
    }
}

public sealed record LobbyTerms(ChanceScale Scale, decimal BasePercent, decimal PercentPerTrust, decimal Cost,
    string SubmissionId = "first");
public sealed record Negotiation(Chamber Chamber, ChanceSnapshot Random, PolicyProgram Policies, bool Confirmed);
