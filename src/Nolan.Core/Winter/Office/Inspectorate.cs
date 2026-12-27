using System.Collections.Immutable;

namespace Nolan.Core.Winter.Office;

public enum InspectionAct { Charter, Imperial, Administrative, Parliamentary, Independent }
public enum InspectionDirector { Crown, Cabinet, House, Agency }
public enum AccessScope { PublicMoney, Contract, Delivery, Employment, PrivateOperations }
public sealed record StatuteVersion(InspectionAct Act, long Promulgated, long Effective);
[Flags]
public enum Notice { None = 0, Crown = 1, Ministries = 2, House = 4, Public = 8 }
public enum Subject { Ministry, CentralGrant, Municipality, FundedBody, PublicContract, PrivateRecords, Army, Royal, Member }
public enum Conflict { None, PreviousRole, DirectInterest }
public enum CaseOrigin { Routine, Player, SpecialEvent }
public enum Charge { Neglect, DeletedEntries, Diversion, InflatedBill, ImproperExchange }
public enum Finding { Open, Established, Inconclusive, Unfounded }
public enum Sanction { Warning, Removal, Submitted }
public enum DecisionMaker { Principal, Substitute }
public enum InterimAction { Decline, PreservePapers, SuspendPayment, SuspendOfficer }
public enum SuspensionGround { Reassignment, CabinetRequest, CourtStay }

[Flags]
public enum Proof
{
    None = 0, Receipt = 1, DeadlineMissed = 2, OriginalRoll = 4, DeletionOrder = 8, Voucher = 16,
    Beneficiary = 32, InflatedInvoice = 64, PriceComparison = 128, ExchangeAgreement = 256, Alibi = 512, Witness = 1024
}

/// <summary>法律按整套版本生效，玩家不能直接传入一组拼接的权限。</summary>
public sealed record InspectorLaw(InspectionDirector Director, Notice Reports,
    bool ExtendedReach, bool StrictRecusal, bool Autonomous)
{
    public static InspectorLaw For(InspectionAct act) => act switch
    {
        InspectionAct.Charter => new(InspectionDirector.Crown, Notice.Crown, false, false, false),
        InspectionAct.Imperial => new(InspectionDirector.Crown, Notice.Crown, true, false, false),
        InspectionAct.Administrative => new(InspectionDirector.Cabinet, Notice.Crown | Notice.Ministries, true, false, false),
        InspectionAct.Parliamentary => new(InspectionDirector.House, Notice.House | Notice.Public, true, true, false),
        InspectionAct.Independent => new(InspectionDirector.Agency, Notice.Crown | Notice.House | Notice.Public, true, true, true),
        _ => throw new ArgumentOutOfRangeException(nameof(act))
    };
}

public sealed record Allegation(Proof Evidence = Proof.None, Finding Verdict = Finding.Open,
    ImmutableArray<Finding> History = default)
{
    internal static Proof Required(Charge charge) => charge switch
    {
        Charge.Neglect => Proof.Receipt | Proof.DeadlineMissed,
        Charge.DeletedEntries => Proof.OriginalRoll | Proof.DeletionOrder,
        Charge.Diversion => Proof.Voucher | Proof.Beneficiary,
        Charge.InflatedBill => Proof.InflatedInvoice | Proof.PriceComparison,
        Charge.ImproperExchange => Proof.ExchangeAgreement | Proof.Beneficiary,
        _ => throw new ArgumentOutOfRangeException(nameof(charge))
    };

    public Allegation Assess(Charge charge, Proof material)
    {
        const Proof valid = Proof.Receipt | Proof.DeadlineMissed | Proof.OriginalRoll | Proof.DeletionOrder |
            Proof.Voucher | Proof.Beneficiary | Proof.InflatedInvoice | Proof.PriceComparison |
            Proof.ExchangeAgreement | Proof.Alibi | Proof.Witness;
        if ((material & ~valid) != 0) throw new ArgumentOutOfRangeException(nameof(material));
        var requirements = Required(charge);
        Proof proof = Evidence | material;
        bool forCharge = proof.HasFlag(requirements) || charge == Charge.DeletedEntries &&
            proof.HasFlag(Proof.OriginalRoll | Proof.Witness);
        bool againstCharge = proof.HasFlag(Proof.Alibi);
        var verdict = forCharge == againstCharge ? Finding.Inconclusive :
            forCharge ? Finding.Established : Finding.Unfounded;
        return this with { Evidence = proof, Verdict = verdict };
    }
}

public sealed record CaseRequest(string Id, Subject Subject, string Target, ImmutableArray<Charge> Charges,
    bool Major = false, Conflict Conflict = Conflict.None, bool Senior = false);

public sealed record InspectionFile(CaseRequest Request, int Month, InspectorLaw Law,
    ImmutableDictionary<Charge, Allegation> Allegations, bool Recused)
{
    public bool Suspended { get; internal init; }
    public Sanction? Disposition { get; internal init; }
    public Sanction? Applied { get; internal init; }
    public ImmutableDictionary<Charge, Sanction> Decisions { get; internal init; } =
        ImmutableDictionary<Charge, Sanction>.Empty;
    public ImmutableDictionary<Charge, Sanction> Executed { get; internal init; } =
        ImmutableDictionary<Charge, Sanction>.Empty;
    public Notice Sent { get; internal init; }
    public Notice Originals { get; internal init; }
    public InterimAction? Temporary { get; internal init; }
    public int ProjectDelayDays { get; internal init; }
    public bool PapersSecured => Temporary == InterimAction.PreservePapers;
    public int AvailableStaff(int staff)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(staff);
        return Status == Finding.Open && Temporary == InterimAction.SuspendOfficer ? Math.Max(0, staff - 1) : staff;
    }
    public long ProjectCompletion(long scheduled)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(scheduled);
        return checked(scheduled + ProjectDelayDays * AdministrativeDesk.Day);
    }

    // 重大案件先逐项查证。对仍有未决指控的案卷，整宗继续列在查。
    public Finding Status => Allegations.Values.Any(x => x.Verdict == Finding.Open) ? Finding.Open :
        Allegations.Values.Any(x => x.Verdict == Finding.Established) ? Finding.Established :
        Allegations.Values.Any(x => x.Verdict == Finding.Inconclusive) ? Finding.Inconclusive : Finding.Unfounded;

    public bool CanDecide(DecisionMaker actor) =>
        actor == (Recused ? DecisionMaker.Substitute : DecisionMaker.Principal);
}

public sealed record MonthlyCases(int Received, int Established, int Inconclusive, int Unfounded, int Open,
    int MajorEstablished, ImmutableArray<string> Batch);

/// <summary>
/// 专项模拟只接收已核实的独立证材。审查、认定与处分分开。
/// 认定接口属于模拟层，玩家只能在职权内选择临时措施、回避、披露和处分。
/// </summary>
public sealed class Inspectorate
{
    private ImmutableDictionary<string, InspectionFile> _files = ImmutableDictionary<string, InspectionFile>.Empty;
    public bool Created { get; private set; }
    public InspectionAct Act { get; private set; } = InspectionAct.Charter;
    public InspectorLaw Law => InspectorLaw.For(Act);
    public long Minute { get; private set; }
    public ImmutableArray<StatuteVersion> History { get; private set; } = [];
    public Subject? Priority { get; private set; }
    public Inspectorate Fork() => (Inspectorate)MemberwiseClone();

    public bool Establish(bool goldenAge, bool foundingFocus)
    {
        if (Created || !goldenAge || !foundingFocus) return false;
        Created = true;
        History = History.Add(new(InspectionAct.Charter, Minute, Minute));
        return true;
    }

    public bool Enact(InspectionAct act, bool passed, bool effective) =>
        effective && Promulgate(act, passed, Minute);

    public bool Promulgate(InspectionAct act, bool passed, long effectiveMinute)
    {
        if (!Created || !passed || !Enum.IsDefined(act) || act == InspectionAct.Charter || act == Act ||
            effectiveMinute < Minute || History[^1].Effective > Minute)
            return false;
        History = History.Add(new(act, Minute, effectiveMinute));
        AdvanceTo(Minute);
        return true;
    }

    public void AdvanceTo(long minute)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minute, Minute);
        Minute = minute;
        if (!Created || History[^1].Effective > minute || Act == History[^1].Act) return;
        Act = History[^1].Act;
        Priority = null;
    }

    public bool Direct(InspectionDirector director, Subject focus)
    {
        if (!MayInspect(focus) || director != Law.Director || Priority == focus) return false;
        Priority = focus;
        return true;
    }

    public bool MayInspect(Subject subject) => Created && (subject switch
    {
        Subject.Ministry or Subject.CentralGrant => true,
        Subject.Municipality or Subject.FundedBody or Subject.PublicContract => Law.ExtendedReach,
        _ => false
    });

    public bool MayDemand(Subject subject, AccessScope scope) => MayInspect(subject) && scope switch
    {
        AccessScope.PrivateOperations => false,
        AccessScope.Employment => subject is Subject.Ministry or Subject.Municipality,
        AccessScope.PublicMoney or AccessScope.Contract or AccessScope.Delivery => true,
        _ => false
    };

    public InspectionFile? File(string id) => _files.GetValueOrDefault(id);

    public bool PrioritySurvey(CaseRequest request, int month, InspectionDirector director,
        AdministrativeDesk payer) => Law.Director == director && Priority == request.Subject &&
        Open(request, month, CaseOrigin.Player, payer);

    public bool Open(CaseRequest request, int month, CaseOrigin origin, AdministrativeDesk? payer = null)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!MayInspect(request.Subject) || string.IsNullOrWhiteSpace(request.Id) ||
            string.IsNullOrWhiteSpace(request.Target) || _files.ContainsKey(request.Id) || month < 0 ||
            !Enum.IsDefined(origin) || !Enum.IsDefined(request.Conflict) || request.Charges.IsDefaultOrEmpty ||
            request.Charges.Any(c => !Enum.IsDefined(c)) || request.Charges.Distinct().Count() != request.Charges.Length ||
            !request.Major && request.Charges.Length != 1 ||
            origin == CaseOrigin.Routine && request.Major && !Law.Autonomous)
            return false;
        if (origin == CaseOrigin.Player)
        {
            var action = request.Subject == Subject.Ministry ? OfficeAction.InspectMinistry : OfficeAction.CheckContract;
            if (payer == null || payer.Request(action, request.Target) != OfficeBlock.None) return false;
        }
        bool recuse = request.Conflict == Conflict.DirectInterest ||
            request.Conflict == Conflict.PreviousRole && Law.StrictRecusal;
        var entries = request.Charges.ToImmutableDictionary(c => c, _ => new Allegation());
        _files = _files.Add(request.Id, new(request, month, Law, entries, recuse));
        return true;
    }

    private bool Replace(InspectionFile file)
    {
        _files = _files.SetItem(file.Request.Id, file);
        return true;
    }

    public bool Recuse(string id)
    {
        if (File(id) is not { Recused: false, Disposition: null } file) return false;
        return Replace(file with { Recused = true });
    }

    public bool SetStay(string id, bool suspend, SuspensionGround authority)
    {
        if (authority != SuspensionGround.CourtStay || File(id) is not { Status: Finding.Open } file ||
            file.Suspended == suspend) return false;
        return Replace(file with { Suspended = suspend });
    }

    public bool Interim(string id, DecisionMaker actor, InterimAction action, bool superiorApproval = false)
    {
        if (!Enum.IsDefined(action) || File(id) is not
            { Status: Finding.Open, Request.Major: true, Suspended: false, Temporary: null } file ||
            !file.CanDecide(actor)) return false;
        if (action == InterimAction.SuspendOfficer &&
            (!MayDemand(file.Request.Subject, AccessScope.Employment) ||
             (file.Request.Senior || file.Request.Subject == Subject.Municipality) && !superiorApproval))
            return false;
        return Replace(file with { Temporary = action, ProjectDelayDays = action == InterimAction.SuspendPayment ? 3 : 0 });
    }

    public bool Assess(string id, Charge charge, Proof materials)
    {
        if (File(id) is not { Suspended: false } file ||
            !file.Allegations.TryGetValue(charge, out var item) || item.Verdict != Finding.Open) return false;
        var assessed = item.Assess(charge, materials);
        var next = file with { Allegations = file.Allegations.SetItem(charge, assessed) };
        if (next.Status != Finding.Open) next = next with { Sent = next.Sent | file.Law.Reports };
        return Replace(next);
    }

    public bool Reopen(string id, Charge charge, Proof additional)
    {
        var alternative = charge == Charge.DeletedEntries ? Proof.Witness : Proof.None;
        if (File(id) is not { Suspended: false } file ||
            !file.Allegations.TryGetValue(charge, out var item) || item.Verdict != Finding.Inconclusive ||
            file.Disposition != null && file.Applied == null ||
            (additional & ~item.Evidence & (Allegation.Required(charge) | alternative | Proof.Alibi)) == 0) return false;
        var combined = item.Assess(charge, additional);
        var old = item.History.IsDefault ? ImmutableArray<Finding>.Empty : item.History;
        var open = combined with { Verdict = Finding.Open, History = old.Add(item.Verdict) };
        return Replace(file with { Allegations = file.Allegations.SetItem(charge, open),
            Disposition = null, Applied = null });
    }

    public bool Publish(string id, DecisionMaker actor, Notice additional)
    {
        const Notice allowed = Notice.Crown | Notice.House | Notice.Ministries | Notice.Public;
        if ((additional & ~allowed) != 0 || File(id) is not { } file || file.Status == Finding.Open ||
            !file.CanDecide(actor) || file.Sent.HasFlag(additional)) return false;
        return Replace(file with { Sent = file.Sent | additional });
    }

    public bool ReleaseOriginal(string id, Notice recipient, bool authorized)
    {
        if (!authorized || recipient is not (Notice.Crown or Notice.House or Notice.Ministries) ||
            File(id) is not { } file || file.Originals.HasFlag(recipient)) return false;
        return Replace(file with { Originals = file.Originals | recipient });
    }

    public bool DisposeCase(string id, DecisionMaker actor, Sanction decision)
    {
        if (!Enum.IsDefined(decision) || File(id) is not
            { Status: Finding.Established, Disposition: null } file || !file.CanDecide(actor)) return false;
        bool requiresReferral = file.Request.Senior || file.Request.Subject == Subject.Municipality;
        var selected = requiresReferral ? Sanction.Submitted : decision;
        var decisions = file.Decisions;
        foreach (var (charge, finding) in file.Allegations)
            if (finding.Verdict == Finding.Established && !decisions.ContainsKey(charge))
                decisions = decisions.Add(charge, selected);
        if (decisions.Count == file.Decisions.Count) return false;
        return Replace(file with { Disposition = selected, Decisions = decisions });
    }

    public bool Execute(string id, Sanction result, bool legalAuthority)
    {
        if (!legalAuthority || result is not (Sanction.Warning or Sanction.Removal) ||
            File(id) is not { Status: Finding.Established, Disposition: { } decision, Applied: null } file ||
            decision != Sanction.Submitted && result != decision) return false;
        var execution = file.Executed;
        foreach (var charge in file.Decisions.Keys)
            if (!execution.ContainsKey(charge)) execution = execution.Add(charge, result);
        return Replace(file with { Applied = result, Executed = execution });
    }

    public MonthlyCases Summary(int month, DecisionMaker actor = DecisionMaker.Principal)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(month);
        var cohort = _files.Values.Where(file => file.Month == month).ToArray();
        int Count(Finding verdict) => cohort.Count(file => file.Status == verdict);
        return new(cohort.Length, Count(Finding.Established), Count(Finding.Inconclusive),
            Count(Finding.Unfounded), Count(Finding.Open),
            cohort.Count(x => x.Request.Major && x.Status == Finding.Established),
            cohort.Where(x => !x.Request.Major && x.Status == Finding.Established &&
                              x.Disposition == null && x.CanDecide(actor))
                .Select(x => x.Request.Id).Order(StringComparer.Ordinal).ToImmutableArray());
    }

    public int DisposeBatch(int month, DecisionMaker actor, Sanction decision)
    {
        if (!Enum.IsDefined(decision)) return 0;
        var ids = Summary(month, actor).Batch;
        foreach (string id in ids) DisposeCase(id, actor, decision);
        return ids.Length;
    }
}
