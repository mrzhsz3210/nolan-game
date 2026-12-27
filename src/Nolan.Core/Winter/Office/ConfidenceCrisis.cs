using System.Collections.Immutable;
using Nolan.Core.Assembly;
using static Nolan.Core.Winter.Office.AdministrativeDesk;
using static Nolan.Core.Winter.Office.ChancellorTrialData;

namespace Nolan.Core.Winter.Office;

public enum Scrutiny { Answer, Censure, Minister, Reshuffle, Government }
public enum DisputeTrigger { OrdinaryBudgetLoss, Unscripted, Compulsory, Escalation, Stake }
public enum ConfidencePhase
{
    Ready, Answered, Censured, RequestedReshuffle, Negotiating, MotionDefeated, MinisterGone, Caretaker,
    Restored, RemovalPending, Proposed, Approved, Ordered, Deadlock, Dismissed, NoQuorum
}
public enum Defense { Explanation, PublishExtract, SeekCrown, Bargain }
public enum CourtPosition { Decline, Endorse, Conditional }
public enum CoalitionChange { Policy, ReplaceFinance }
public sealed record ConfidenceEvent(long Minute, string Text);
public sealed record WinterCommitment(string Recipient, string Wording, long Due, int Penalty, long? Settled = null,
    bool Broken = false);

/// <summary>同一张暂缓令的问责。风险、事前磋商和到会投票分开。动议不共用法案的决胜票。</summary>
public sealed partial class ConfidenceCrisis
{
    public ConfidenceCrisis(WinterGovernment government, CourtPosition? inherited = null)
    {
        Office = government;
        Inherited = inherited;
    }

    public WinterGovernment Office { get; }
    public long Minute => Office.Minute;
    public AssemblyRoster Roster { get; private set; } = House;
    public ConfidencePhase Phase { get; private set; }
    public Scrutiny? Motion { get; private set; }
    public long? FirstAt { get; private set; }
    public long? LastAt { get; private set; }
    public OfficeRoll? Negative { get; private set; }
    public OfficeRoll? Positive { get; private set; }
    public MinistryBill? AtStake { get; private set; }
    public CourtPosition? Inherited { get; }
    public CourtPosition? CrownReply { get; private set; }
    public CoalitionChange? Restructuring { get; private set; }
    public ImmutableArray<ConfidenceEvent> Archive { get; private set; } = [];
    public ImmutableHashSet<Defense> Taken { get; private set; } = [];
    public WinterCommitment? Promise { get; private set; }
    public bool Reminder => Promise is { Settled: null } p && Minute >= p.Due - Day && Minute < p.Due;
    public bool ReformAvailable => Phase == ConfidencePhase.Caretaker && !Restructuring.HasValue && Minute < LastAt;
    public int HouseTrust => Office.Court.Trust[Observer.House];
    public bool CanRequestCrown => Phase == ConfidencePhase.Negotiating && !CrownReply.HasValue &&
        (Inherited.HasValue || Office.Court.Trust[Observer.Crown] >= 40 && Office.Court.Politics.Rupture == null);
    public bool CanUseExtract => Office.OpenedInquiry <= Minute &&
        Office.Court.Cabinet.MayCite(Agenda.Relief, true) &&
        Office.Court.Papers.CanUseOriginal("register", Office.Court.Desk.Mandate);
    private void Note(string entry) => Archive = Archive.Add(new(Minute, entry));

    public bool Permitted(Scrutiny subject) => Office.Basis != null && subject switch
    {
        Scrutiny.Answer => true,
        Scrutiny.Censure => Office.Basis != GoverningBasis.Decree,
        Scrutiny.Minister => Office.BrandtInOffice && Office.Basis is GoverningBasis.Executive or GoverningBasis.Cabinet,
        Scrutiny.Reshuffle or Scrutiny.Government => Office.Basis == GoverningBasis.Cabinet,
        _ => false
    };

    public bool Open(Scrutiny subject, DisputeTrigger trigger, int severity = 0, bool priorDelay = false,
        bool factionDemand = false, MinistryBill? bill = null)
    {
        if (Phase != ConfidencePhase.Ready || !Permitted(subject) || !CanUseExtract || Office.Restricted) return false;
        bool scripted = trigger switch
        {
            DisputeTrigger.Compulsory => true,
            DisputeTrigger.Escalation => severity >= 2 &&
                severity + (priorDelay ? 2 : 0) + (factionDemand ? 2 : 0) + (HouseTrust < 40 ? 1 : 0) >= 6,
            DisputeTrigger.Stake => subject == Scrutiny.Government &&
                bill is { Kind: BillKind.Treasury, Listed: true, Roll: null } && bill.Owner == Office,
            _ => false
        };
        if (!scripted) return false;
        Motion = subject;
        if (trigger == DisputeTrigger.Stake) AtStake = bill;
        Phase = subject switch
        {
            Scrutiny.Answer => ConfidencePhase.Answered,
            Scrutiny.Censure => ConfidencePhase.Censured,
            Scrutiny.Reshuffle => ConfidencePhase.RequestedReshuffle,
            _ => ConfidencePhase.Negotiating
        };
        if (Phase == ConfidencePhase.Negotiating) FirstAt = Minute + 30L * Day;
        Note(subject switch
        {
            Scrutiny.Answer => "财政部公开答复，另查经办经过。",
            Scrutiny.Censure => "议会谴责并建议免职。",
            Scrutiny.Reshuffle => "议会要求改组，尚未表决。",
            Scrutiny.Minister => "正式提出不信任财政大臣动议。",
            _ => AtStake == null ? "正式提出不信任政府动议。" : "以政府存续为续拨案担保，分开表决。"
        });
        return true;
    }

    public bool DecideBill(bool carried)
    {
        if (Phase != ConfidencePhase.Negotiating || AtStake is not { Roll: null }) return false;
        var vote = OfficeRoll.Winter(HouseQuestion.Ordinary, Roster, carried);
        if (!AtStake.Hear(vote)) return false;
        if (!carried) Require(vote.DecideTie(false));
        else Require(AtStake.Sign(true));
        Note(carried ? "续拨案获通过并签署。" : "续拨案平票，御前决胜票反对。");
        return true;
    }

    public bool Negotiate(Defense way, bool legalRelease = false, CourtPosition answer = CourtPosition.Decline)
    {
        if (Phase != ConfidencePhase.Negotiating || Minute >= FirstAt || Taken.Contains(way) ||
            !Enum.IsDefined(way)) return false;
        switch (way)
        {
            case Defense.Explanation:
                if (!CanUseExtract) return false;
                Office.Court.Trust.Learn(Observer.House, "public-answer", Minute, 2);
                Note("本人到会说明暂缓日和署名。");
                break;
            case Defense.PublishExtract:
                if (!legalRelease || !CanUseExtract) return false;
                Note("依批准公布核款摘要，卷中姓名不外传。");
                break;
            case Defense.SeekCrown:
                if (!CanRequestCrown || !Enum.IsDefined(answer)) return false;
                CrownReply = Inherited ?? answer;
                Note(CrownReply switch
                {
                    CourtPosition.Decline => "御前不作担保。",
                    CourtPosition.Conditional => "御前要求先公布合法摘要。",
                    _ => "御前公开支持。"
                });
                break;
            case Defense.Bargain:
                if (!Pledge("第三十席独立议员", FirstAt!.Value)) return false;
                break;
        }
        Taken = Taken.Add(way);
        return true;
    }

    private bool Pledge(string recipient, long poll)
    {
        if (Promise != null || !Office.Court.Desk.SpendOnDebate(3)) return false;
        Promise = new(recipient, "表决后五日内提交一份去名核款表", poll + 5L * Day, 4);
        Note($"向{recipient}保证{Promise.Wording}，交涉支付三点。");
        return true;
    }

    public bool PledgeReform()
    {
        if (Phase != ConfidencePhase.Caretaker || Restructuring == null || Minute >= LastAt) return false;
        return Pledge("审计派第十七席议员", LastAt!.Value);
    }

    public bool KeepPromise(bool legallyReleased)
    {
        if (Promise is not { Settled: null } p || !legallyReleased || !CanUseExtract ||
            Minute < p.Due - 5L * Day || Minute >= p.Due) return false;
        Promise = p with { Settled = Minute };
        Note("依约送达去名核款表。");
        return true;
    }

    public bool Restructure(CoalitionChange plan)
    {
        if (!ReformAvailable || !Enum.IsDefined(plan) || Office.Court.Desk.PoliticalPoints < 2) return false;
        if (plan == CoalitionChange.ReplaceFinance && !Office.VacateFinance(AppointmentCause.Reshuffle)) return false;
        Require(Office.Court.Desk.SpendOnDebate(2));
        Restructuring = plan;
        Note(plan == CoalitionChange.Policy ? "改按批次复核，未动已付款。" : "布兰特交接，接任手续待信任表决。");
        return true;
    }

    public bool RegisterVacancy()
    {
        if (Phase != ConfidencePhase.Caretaker || Minute >= LastAt || Roster.IncumbentCount != 46) return false;
        Roster = Roster.RemoveMember("member-44");
        Note("第四十四席原议员已依法离任，尚无继任。");
        return true;
    }
}
