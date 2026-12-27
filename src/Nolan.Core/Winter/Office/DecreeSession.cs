using System.Collections.Immutable;

namespace Nolan.Core.Winter.Office;

public sealed record WithdrawalOrder(long SignedAt, long EffectiveAt);
public enum WithdrawalBlock { None, NoMandate, Decided, Phase, Prestige, Trust, Dependence }
public sealed record PoliticalLinks(bool CouncilSpeaker, bool ParliamentaryFriends, bool CitySupport, bool Contacts);
public enum CrisisPath { ConveneCouncil, CityStatement, ContactColleague, ParliamentaryAppeal, ReconstructFile, SendTestimony }
public enum OfficeLoss { Withdrawal, Dismissal }

public sealed partial class AdministrativeDesk
{
    public int AddedCrownPressure { get; private set; }

    // 专属决议仍用普通决议的费用、冷却和同一份政治点数。材料必须已送至实际行动者。
    public OfficeBlock Compete(Executive actor, OfficeAction action, Ministry owner, string? project,
        OfficePolitics politics, OfficeTrust trust, OfficeDossier records, string paper)
    {
        var date = DecreeSession.DateAt(Minute);
        bool personal = action == OfficeAction.Mediate;
        if (action is not (OfficeAction.Mediate or OfficeAction.ImperialReview) ||
            actor != (personal ? Executive.Princess : Executive.Emperor) || !Mandate.Decree ||
            !(politics.Caution <= date || politics.Rupture <= date) ||
            personal && !Mandate.CanCoordinate(project)) return OfficeBlock.Authority;
        if (records.Reader != (personal ? "irena" : "oswin") ||
            records.Receipt(paper) is not long arrived || arrived > Minute ||
            !(personal ? records.CanUseOriginal(paper, Mandate) : records.HasOriginal(paper)))
            return OfficeBlock.Prerequisite;

        string id = $"competition-{actor}-{paper}";
        int month = (date.Year - 1028) * 12 + date.Month;
        if (!Dependence.Accepts(id, month, owner, project)) return OfficeBlock.Prerequisite;
        var result = RunDecision(action, project ?? owner.ToString());
        if (result != OfficeBlock.None) return result;
        Dependence.Record(id, month, owner, personal, true, project);
        if (personal)
        {
            trust.Learn(Observer.Ministries, id, Minute, 2);
            trust.Learn(Observer.Crown, id, Minute, -1);
        }
        else AddedCrownPressure += 2;
        return OfficeBlock.None;
    }
}

/// <summary>
/// 同案交接的分钟时钟。玩家有意签发或前篇留下明确日期才能启动撤令。
/// 国策槽、工程与科研由其原系统承接，交接本身不重新启动这些工作。
/// </summary>
public sealed class DecreeSession
{
    private static readonly DateOnly Epoch = new(1028, 1, 1);
    internal static DateOnly DateAt(long minute) => Epoch.AddDays(checked((int)(minute / AdministrativeDesk.Day)));
    public static long At(DateOnly day) => (long)(day.DayNumber - Epoch.DayNumber) * AdministrativeDesk.Day;

    public DecreeSession(AdministrativeDesk desk, Cabinet cabinet, OfficeDossier papers, OfficePolitics politics,
        OfficeTrust trust, PoliticalLinks links, int prestige, WithdrawalOrder? history = null)
    {
        if (desk.Minute != cabinet.Minute || papers.Reader != "irena" || prestige < 0 ||
            history != null && (history.SignedAt < 0 || history.SignedAt > history.EffectiveAt ||
                                history.EffectiveAt < desk.Minute || !desk.Mandate.Decree))
            throw new ArgumentException("Inconsistent handover history.");
        Desk = desk;
        Cabinet = cabinet;
        Papers = papers;
        Politics = politics;
        Trust = trust;
        Links = links;
        Prestige = prestige;
        Order = history;
        Cabinet.HandOver(Desk.Mandate);
        if (Order?.EffectiveAt == Minute) Revoke();
    }

    public AdministrativeDesk Desk { get; private set; }
    public Cabinet Cabinet { get; private set; }
    public OfficeDossier Papers { get; private set; }
    public OfficePolitics Politics { get; private set; }
    public OfficeTrust Trust { get; private set; }
    public PoliticalLinks Links { get; private set; }
    public int Prestige { get; private set; }
    internal bool SpendPrestige(int cost)
    {
        if (cost <= 0 || Prestige < cost) return false;
        Prestige -= cost;
        return true;
    }
    public long Minute => Desk.Minute;
    public WithdrawalOrder? Order { get; private set; }
    public bool InCrisis { get; private set; }
    public OfficeLoss? LostBy { get; private set; }
    public long? LostAt { get; private set; }
    public bool BadEndingLocked => LostAt.HasValue;
    public ImmutableArray<CrisisPath> History { get; private set; } = [];
    public bool SecondFocusEnabled => Desk.Mandate.Decree || Desk.Mandate.StatutoryPost;
    private bool _prepared;

    public DecreeSession Fork()
    {
        var copy = (DecreeSession)MemberwiseClone();
        copy.Desk = Desk.Fork();
        copy.Cabinet = Cabinet.Fork();
        copy.Papers = Papers.Fork();
        copy.Politics = Politics.Fork();
        copy.Trust = Trust.Fork();
        return copy;
    }

    // 阶段、行动、威望、信任、依赖同时检查。试演只设威望门槛，不扣威望。
    public WithdrawalBlock Inspect(bool actionOpen)
    {
        if (Order != null) return WithdrawalBlock.Decided;
        if (!Desk.Mandate.Decree || Desk.Mandate.StatutoryPost || Desk.Mandate.Reigned)
            return WithdrawalBlock.NoMandate;
        if (!actionOpen || !(Politics.Rupture <= DateAt(Minute))) return WithdrawalBlock.Phase;
        if (Prestige < 70) return WithdrawalBlock.Prestige;
        if (Trust[Observer.Crown] > 30) return WithdrawalBlock.Trust;
        return Desk.Dependence.Overall > 10 ? WithdrawalBlock.Dependence : WithdrawalBlock.None;
    }

    public bool Limit(DecreeLimit measure, bool actionOpen, string? project = null)
    {
        if (!actionOpen || Order != null || !(Politics.Rupture <= DateAt(Minute)) ||
            (measure is DecreeLimit.Coordination or DecreeLimit.Signature) &&
            (project == null || !Desk.Dependence.Ongoing(project))) return false;
        var limited = Desk.Mandate.Limit(measure, project);
        if (limited == Desk.Mandate) return false;
        Apply(limited);
        return true;
    }

    public bool Petition(string paper)
    {
        if (!Desk.Mandate.Holds(Power.Petition) || Order?.SignedAt <= Minute ||
            !Papers.CanUseOriginal(paper, Desk.Mandate) || !(Papers.Receipt(paper) <= Minute) ||
            !(Politics.Tension <= DateAt(Minute))) return false;
        return Trust.Learn(Observer.Crown, $"compromise-{paper}", Minute, 3);
    }

    public bool PrepareSupport()
    {
        if (_prepared || !Desk.Mandate.Decree || !Links.Contacts ||
            !(Politics.Tension <= DateAt(Minute))) return false;
        _prepared = true;
        Links = Links with { ParliamentaryFriends = true };
        return true;
    }

    public bool Sign(bool actionOpen, long effectiveAt)
    {
        if (effectiveAt < Minute || Inspect(actionOpen) != WithdrawalBlock.None) return false;
        Order = new(Minute, effectiveAt);
        if (effectiveAt == Minute) Revoke();
        return true;
    }

    private void Apply(IrenaMandate mandate)
    {
        Desk.SetMandate(mandate, Desk.FormalBreak, Desk.InquiryMandate);
        Cabinet.HandOver(mandate);
    }

    private void Revoke()
    {
        Apply(Desk.Mandate.ChangeDecree(false));
        if (!Desk.Chair && !Desk.Mandate.StatutoryPost && !Desk.Mandate.Reigned)
            Lock(OfficeLoss.Withdrawal);
    }

    private void Lock(OfficeLoss reason)
    {
        InCrisis = true;
        LostAt ??= Minute;
        LostBy ??= reason;
    }

    internal void TakeOffice(Power rights)
    {
        // 试案的交接条款只替换旧授权，没有政治性撤令。
        Apply(Desk.Mandate.Appoint(true, rights).ChangeDecree(false));
    }

    internal void Vacate(bool dismissed)
    {
        Apply(Desk.Mandate.Vacate());
        if (dismissed) Lock(OfficeLoss.Dismissal);
    }

    internal void Accede(Power powers)
    {
        Apply(Desk.Mandate.Succeed(true, powers));
    }

    public ImmutableArray<CabinetItem> AdvanceTo(long target)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(target, Minute);
        ImmutableArray<CabinetItem> completed = [];
        if (Order is { } order && Minute < order.EffectiveAt && order.EffectiveAt <= target)
        {
            Desk.AdvanceTo(order.EffectiveAt);
            completed = Cabinet.AdvanceTo(order.EffectiveAt);
            Revoke();
        }
        Desk.AdvanceTo(target);
        return completed.AddRange(Cabinet.AdvanceTo(target));
    }

    public void UpdateLinks(PoliticalLinks current) => Links = current;

    public bool Can(CrisisPath path)
    {
        if (!InCrisis || History.Contains(path)) return false;
        return path switch
        {
            CrisisPath.ConveneCouncil => Links.CouncilSpeaker,
            CrisisPath.CityStatement => Links.CitySupport && History.Contains(CrisisPath.ConveneCouncil),
            CrisisPath.ContactColleague => Links.Contacts,
            CrisisPath.ParliamentaryAppeal => Links.ParliamentaryFriends || History.Contains(CrisisPath.CityStatement),
            CrisisPath.ReconstructFile => Papers.Evidence != RecordSource.None,
            CrisisPath.SendTestimony => History.Contains(CrisisPath.ReconstructFile) &&
                (History.Contains(CrisisPath.ContactColleague) || History.Contains(CrisisPath.ParliamentaryAppeal)),
            _ => false
        };
    }

    public bool Take(CrisisPath path)
    {
        if (!Can(path)) return false;
        History = History.Add(path);
        // 仅送自己的回忆与证言，不凭记忆恢复调卷权或取得原件。
        if (path == CrisisPath.SendTestimony) Trust.Learn(Observer.House, "testimony", Minute, 1);
        return true;
    }
}
