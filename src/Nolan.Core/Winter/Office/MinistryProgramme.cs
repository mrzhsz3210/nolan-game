using System.Collections.Immutable;
using static Nolan.Core.Winter.Office.AdministrativeDesk;

namespace Nolan.Core.Winter.Office;

public enum CourtAction { Amend, Split, Defer, Assess, Publish, Alternative, Oppose, Rally }
public sealed record CourtRequest(CourtAction Action, long At, bool Accepted);

/// <summary>同一届常会。两份退回案先占位，御前案与政府案争用同一余额。</summary>
public sealed class MinistryAgenda(WinterGovernment office)
{
    public int Remaining { get; private set; } = 5;
    public ImmutableArray<string> Docket { get; private set; } = [];
    public ImmutableArray<string> Extraordinary { get; private set; } = [];
    public ImmutableArray<CourtRequest> Requests { get; private set; } = [];
    public bool CrownDeferred => Requests.Any(r => r is { Action: CourtAction.Defer, Accepted: true });
    public bool Priority { get; private set; }
    public bool Has(string id) => Docket.Contains(id) || Extraordinary.Contains(id);
    public bool Open()
    {
        if (!Docket.IsEmpty) return false;
        Docket = ["returned-fuel", "returned-roads"];
        Remaining -= Docket.Length;
        return true;
    }

    public bool Petition(CourtAction act, bool accepted, bool alreadyVoted = false, bool disclosed = false)
    {
        if (!office.Can(MinistryTask.Coordination) || !Enum.IsDefined(act) ||
            Requests.Any(r => r.Action == act) || alreadyVoted || Has("crown") ||
            act == CourtAction.Publish && !disclosed) return false;
        Requests = Requests.Add(new(act, office.Minute, accepted));
        return true;
    }

    public bool Negotiate(bool chairAccepted)
    {
        if (!chairAccepted || Priority || Docket.IsEmpty || Has("crown") || Has("ministry") ||
            !office.Can(MinistryTask.Coordination) || !office.Court.Desk.SpendOnDebate(2)) return false;
        Priority = true;
        return true;
    }

    public bool ScheduleCrown() => !CrownDeferred && (!Priority || Has("ministry")) && Place("crown", 2, false);

    internal bool Schedule(BillKind kind, bool temporary) =>
        Place("ministry", kind switch { BillKind.Ordinary => 1, BillKind.Treasury => 2, _ => 5 }, temporary);

    private bool Place(string id, int cost, bool temporary)
    {
        if (Docket.IsEmpty || Has(id)) return false;
        if (temporary)
        {
            // 专项试算一次临时会可办一案，不补常会点数。
            if (!Extraordinary.IsEmpty || !office.Can(MinistryTask.Coordination) ||
                !office.Court.Desk.SpendOnDebate(4)) return false;
            Extraordinary = Extraordinary.Add(id);
        }
        else
        {
            if (cost > Remaining) return false;
            Docket = Docket.Add(id);
            Remaining -= cost;
        }
        return true;
    }
}

/// <summary>托管可做账，不替玩家作政治选择。实收须在法定生效和预算授权之后。</summary>
public sealed class MinistryBill(WinterGovernment office, BillKind kind)
{
    internal WinterGovernment Owner => office;
    public MinistryAgenda Agenda { get; } = new(office);
    public BillKind Kind => kind;
    public bool NeedsFiled { get; private set; }
    public bool Drafted { get; private set; }
    public bool Managed { get; private set; }
    public Filing FiledBy { get; private set; }
    public bool Listed => Agenda.Has("ministry");
    public OfficeRoll? Roll { get; private set; }
    public long? SignedAt { get; private set; }
    public long? EffectiveAt { get; private set; }
    public bool Effective => EffectiveAt <= office.Minute;
    public decimal Authorized => Effective && kind == BillKind.Treasury ? 2000 : 0;
    public decimal Transferred { get; private set; }

    public bool FileNeeds(bool managed)
    {
        if (NeedsFiled || !office.Can(MinistryTask.Routine)) return false;
        NeedsFiled = true;
        Managed = managed;
        return true;
    }
    public bool Prepare(bool reviewed)
    {
        if (!NeedsFiled || !reviewed || Drafted || !office.Can(MinistryTask.Coordination)) return false;
        Drafted = true;
        return true;
    }
    public bool Submit(Filing signer, bool advancePermission = false)
    {
        if (!Drafted || FiledBy != Filing.None || signer == Filing.None || signer != office.Route(kind) ||
            signer == Filing.ByLeave && !advancePermission) return false;
        FiledBy = signer;
        return true;
    }
    public bool Schedule(bool temporary = false) => FiledBy != Filing.None && Agenda.Schedule(kind, temporary);
    public bool Hear(OfficeRoll roll)
    {
        if (!Listed || Roll != null || roll.Question != (kind == BillKind.DesignatedReform
            ? HouseQuestion.Reform : HouseQuestion.Ordinary) || roll.Decision == CentralDecision.NoQuorum) return false;
        Roll = roll;
        return true;
    }
    public bool Sign(bool authorized)
    {
        if (!authorized || SignedAt.HasValue || Roll?.Decision != CentralDecision.Passed) return false;
        SignedAt = office.Minute;
        EffectiveAt = checked(office.Minute + 2L * Day);
        return true;
    }
    public bool Transfer(decimal available)
    {
        if (available <= 0 || decimal.Round(available, 2) != available || Authorized <= Transferred) return false;
        Transferred += Math.Min(Authorized - Transferred, available);
        return true;
    }
}

public enum PilotTown { Dorlin, Wittingen }
public sealed record TownContract(PilotTown Town, int Spent, bool Effective, long At);
public enum TrialAuthority { NationalFundingRejected, LocalBan }

/// <summary>试点的禁止和被否决的款项跟随同一事项，不以报件标题或承办部门辨认。</summary>
public sealed class ContractPilot(WinterGovernment office, TrialAuthority ruling)
{
    public ImmutableDictionary<PilotTown, TownContract> Contracts { get; private set; } =
        ImmutableDictionary<PilotTown, TownContract>.Empty;
    public bool Unlocked => Contracts.Count == 2 && Contracts.Values.All(c => c.Effective);
    public bool Started { get; private set; }
    public bool EarlierChapterClosed { get; private set; }
    public int OccupiedSlots => Started ? 1 : 0;
    public bool TryLocal(PilotTown town, bool localLaw, bool localConsent, int cash, bool implemented,
        bool resubmitGrant = false)
    {
        if (!office.Can(MinistryTask.Coordination) || !Enum.IsDefined(town) || Contracts.ContainsKey(town) ||
            ruling != TrialAuthority.NationalFundingRejected || resubmitGrant || !localLaw || !localConsent) return false;
        int cost = town == PilotTown.Dorlin ? 80 : 60;
        if (cash < cost) return false;
        Contracts = Contracts.Add(town, new(town, cost, implemented, office.Minute));
        return true;
    }

    public void InheritDecision() => EarlierChapterClosed = true;
    public bool Start(Executive player, bool freeSlot)
    {
        if (EarlierChapterClosed || player != Executive.Emperor || !freeSlot || Started || !Unlocked) return false;
        Started = true;
        return true;
    }
}
