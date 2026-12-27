using System.Collections.Immutable;
using Nolan.Core.Assembly;
using Nolan.Core.Chance;
using static Nolan.Core.Winter.Office.AdministrativeDesk;

namespace Nolan.Core.Winter.Office;

public enum SelectionClause { Crown, Elected, Confirmed }
public enum AuthorityClause { Limited, Executive, Responsible }
public enum RemovalClause { Crown, Report, Confirm }
public enum SuccessionClause { Both, Leave, Interim }

/// <summary>独立试验的四组条款。组合限制和兼任办法只是试算，不推定正式宪法的内容。</summary>
public sealed record ChancellorTerms(SelectionClause Selection, AuthorityClause Authority, RemovalClause Removal,
    SuccessionClause Succession)
{
    public bool Compatible(bool coalition) =>
        WinterConstitutions.Versions.Any(v => v.Terms == this) &&
        (Authority != AuthorityClause.Responsible || Selection != SelectionClause.Crown || coalition);

    public string Version => $"winter-{(int)Selection}{(int)Authority}{(int)Removal}{(int)Succession}";
}

public enum CentralDecision { Waiting, NoQuorum, Abstention, Tie, Rejected, Passed }
public enum SpeakerAction { Preside, Withdraw, SpeakAndLeave }
public enum CityApproach { Consult, Promise, Lobby }
public sealed record CityDecision(int City, string Version, decimal Yes, decimal No, long At, long NoticeAt)
{
    public bool Approved => Yes > 50;
    public decimal Abstention => 100 - Yes - No;
}

public sealed record CentralRecord(long At, string Version, int Seats, int Present, int Yes, int No,
    CentralDecision Decision, bool? CastingVote);

/// <summary>第 38 章的同一版修正案。从一次正式提交开始，法定出席、实到和票向分别计算。</summary>
public sealed class ChancellorAmendment
{
    public const int Capital = 0, WhiteElm = 4, CityCount = 20, Required = 14;
    private ChanceSession _random;
    private ImmutableHashSet<int> _paused = [];
    private ImmutableHashSet<int> _administered = [];
    public ChancellorAmendment(ChancellorTerms terms, bool coalition, bool speaker, long minute,
        int points = 12, ulong seed = 0)
    {
        ArgumentNullException.ThrowIfNull(terms);
        if (!terms.Compatible(coalition)) throw new ArgumentException("试案的条款互斥或缺少议会支持。", nameof(terms));
        ArgumentOutOfRangeException.ThrowIfNegative(minute);
        ArgumentOutOfRangeException.ThrowIfNegative(points);
        Terms = terms;
        IsSpeaker = speaker;
        Minute = minute;
        Points = points;
        _random = new(seed);
    }

    public ChancellorTerms Terms { get; }
    public bool IsSpeaker { get; private set; }
    public bool LeaveCouncil()
    {
        if (!IsSpeaker || Conflict != null || Votes.ContainsKey(Capital)) return false;
        IsSpeaker = false;
        return true;
    }
    public long Minute { get; private set; }
    public int Points { get; private set; }
    public long? Submitted { get; private set; }
    public bool WrittenPermission { get; private set; }
    public ImmutableArray<CentralRecord> Central { get; private set; } = [];
    public CentralDecision Decision => Central.IsEmpty ? CentralDecision.Waiting : Central[^1].Decision;
    public long? RetryAt { get; private set; }
    public long? Until { get; private set; }
    public long? Signed { get; private set; }
    public long? Sealed { get; private set; }
    public long? Published { get; private set; }
    public long? Effective { get; private set; }
    public bool InForce => Effective <= Minute;
    public bool RouteClosed => Until <= Minute && Approvals < Required;
    public bool InLocalPeriod => Until > Minute && Published == null;
    public ImmutableDictionary<int, CityDecision> Votes { get; private set; } = ImmutableDictionary<int, CityDecision>.Empty;
    public int Approvals => Votes.Values.Count(v => v.Approved);
    public int KnownApprovals => Votes.Values.Count(v => v.Approved && v.NoticeAt <= Minute);
    public SpeakerAction? Conflict { get; private set; }
    public CityApproach? Approach { get; private set; }
    public long? PromiseAt { get; private set; }
    public decimal WhiteElmYes { get; private set; } = 48m;
    public int LobbyRolls => _random.Capture().Results.Count;

    public ChancellorAmendment Fork(ulong? playerSeed = null)
    {
        var copy = (ChancellorAmendment)MemberwiseClone();
        var old = _random.Capture();
        copy._random = playerSeed is ulong seed
            ? ChanceSession.RestoreForPlayer(old, seed) : ChanceSession.RestoreForReplay(old);
        return copy;
    }

    public void AdvanceTo(long minute)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minute, Minute);
        Minute = minute;
    }

    public bool Submit(bool emperor, bool writtenPermission = false)
    {
        if (!(emperor || writtenPermission) || Submitted.HasValue || Until.HasValue || RetryAt > Minute ||
            Decision is not (CentralDecision.Waiting or CentralDecision.Rejected)) return false;
        Submitted = Minute;
        WrittenPermission = !emperor;
        return true;
    }

    public bool Vote(AssemblyAttendance sitting, int yes, int no)
    {
        ArgumentNullException.ThrowIfNull(sitting);
        if (!Submitted.HasValue || yes < 0 || no < 0 || yes > sitting.PresentCount - no) return false;
        var decision = !sitting.HasQuorum(AssemblyMatter.ConstitutionalAmendment) ? CentralDecision.NoQuorum :
            yes == 0 && no == 0 ? CentralDecision.Abstention : yes == no ? CentralDecision.Tie :
            yes > no ? CentralDecision.Passed : CentralDecision.Rejected;
        Central = Central.Add(new(Minute, Terms.Version, sitting.Roster.StatutorySeatCount, sitting.PresentCount,
            yes, no, decision, null));
        Submitted = null;
        Resolve(decision);
        return true;
    }

    public bool BreakTie(bool support)
    {
        if (Decision != CentralDecision.Tie) return false;
        var decision = support ? CentralDecision.Passed : CentralDecision.Rejected;
        Central = Central.SetItem(Central.Length - 1, Central[^1] with { Decision = decision, CastingVote = support });
        Resolve(decision);
        return true;
    }

    private void Resolve(CentralDecision decision)
    {
        if (decision == CentralDecision.Passed) Until = checked(Minute + 30L * Day);
        if (decision == CentralDecision.Rejected)
            RetryAt = DecreeSession.At(DecreeSession.DateAt(Minute).AddMonths(3)) + Minute % Day;
    }

    public bool SetCity(int city, bool takenOver, bool suspended)
    {
        if (city is < 0 or >= CityCount || !InLocalPeriod) return false;
        _administered = takenOver ? _administered.Add(city) : _administered.Remove(city);
        _paused = suspended ? _paused.Add(city) : _paused.Remove(city);
        return true;
    }

    public bool Administered(int city) => _administered.Contains(city);
    public bool CanMeet(int city) => city is >= 0 and < CityCount && InLocalPeriod &&
        !_paused.Contains(city) && !Votes.ContainsKey(city);

    public bool AddressConflict(SpeakerAction act)
    {
        if (!Enum.IsDefined(act) || !IsSpeaker || !CanMeet(Capital) || Conflict != null) return false;
        Conflict = act;
        return true;
    }

    // 白榆有 10% 未决定的议席，试案把三种谈法作为互斥选择。先判定，开会和送达另记。
    public bool Negotiate(CityApproach approach, bool authorized)
    {
        if (!authorized || !CanMeet(WhiteElm) || Approach != null || !Enum.IsDefined(approach)) return false;
        int cost = approach switch { CityApproach.Lobby => 4, CityApproach.Consult => 2, _ => 0 };
        long through = Minute + (approach == CityApproach.Lobby ? 2 : 1) * Day;
        if (Points < cost || through >= Until) return false;
        Points -= cost;
        AdvanceTo(through);
        Approach = approach;
        switch (approach)
        {
            case CityApproach.Promise:
                PromiseAt = Minute;
                WhiteElmYes += 4;
                break;
            case CityApproach.Lobby:
                _random.TryResolve(new(Terms.Version, "elm-lobby"), 55, out var result);
                if (result.Succeeded) WhiteElmYes += 4;
                break;
            default:
                WhiteElmYes += 2;
                break;
        }
        return true;
    }

    public bool DecideCity(int city, decimal yes, decimal no, bool proxy = false)
    {
        if (!CanMeet(city) || city == WhiteElm || proxy ||
            city == Capital && IsSpeaker && Conflict == null) return false;
        return RecordCity(city, yes, no);
    }

    public bool DecideWhiteElm() => CanMeet(WhiteElm) && RecordCity(WhiteElm, WhiteElmYes, 42);

    private bool RecordCity(int city, decimal yes, decimal no)
    {
        if (yes < 0 || no < 0 || yes > 100 - no) return false;
        Votes = Votes.Add(city, new(city, Terms.Version, yes, no, Minute, checked(Minute + 360)));
        return true;
    }

    public bool Sign()
    {
        if (Signed.HasValue || KnownApprovals < Required) return false;
        Signed = Minute;
        return true;
    }

    public bool Seal()
    {
        if (Sealed.HasValue || Signed == null) return false;
        Sealed = Minute;
        return true;
    }

    public bool Promulgate(long effective)
    {
        if (Published.HasValue || Sealed == null || effective < Minute) return false;
        Published = Minute;
        Effective = effective;
        return true;
    }
}
