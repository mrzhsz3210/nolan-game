using static Nolan.Core.Winter.Office.AdministrativeDesk;

namespace Nolan.Core.Winter.Office;

public enum Instrument { Ordinary, ReliefReview, LocalTakeover, Budget, Adjudication, Constitution, Appointment, FinanceMinister }
public sealed record PortfolioChange(long At, Instrument Subject, bool RequiresSignature);

/// <summary>
/// 同一次合法就职建立的历史。首任不再选举。试案中旧授权在就职时交接，
/// 兼任手续、常设相位、现任人和登基后的实权分别核对。没有补写继任人。
/// </summary>
public sealed class ChancellorTenure
{
    private ChancellorTenure(ChancellorAmendment vote, DecreeSession court)
    {
        Terms = vote.Terms;
        Accession = vote.Effective!.Value;
        Spirit = new(Terms, Accession);
        PromiseAt = vote.PromiseAt;
        Court = court;
        var rights = Terms.Authority == AuthorityClause.Limited ? Power.Chair | Power.Peruse | Power.Petition :
            Power.Decree;
        Court.TakeOffice(rights);
        Court.AdvanceTo(vote.Minute);
    }

    public static ChancellorTenure? Begin(ChancellorAmendment vote, DecreeSession court)
    {
        ArgumentNullException.ThrowIfNull(vote);
        ArgumentNullException.ThrowIfNull(court);
        if (!vote.InForce || vote.Effective != court.Minute || court.Order != null || !court.Desk.Mandate.Decree ||
            court.Desk.Mandate.StatutoryPost || court.Desk.Mandate.Reigned) return null;
        return new(vote, court);
    }

    public DecreeSession Court { get; private set; }
    public ChancellorTerms Terms { get; }
    public ConstitutionalSpirit Spirit { get; private set; }
    public long Accession { get; }
    public long? PromiseAt { get; }
    public bool OfficeExists => Minute >= Accession;
    public bool Incumbent => Court.Desk.Mandate.StatutoryPost;
    public bool Reigned => Court.Desk.Mandate.Reigned;
    public long Minute => Court.Minute;
    public long? Requested { get; private set; }
    public long? Reported { get; private set; }
    public long? Confirmed { get; private set; }
    public long? DismissalAt { get; private set; }
    public long? TransferAt { get; private set; }
    public bool ChiefJustice { get; private set; }
    public bool CaseRecusal { get; private set; }
    public bool CanSitInCase(bool separateAppointment, bool personalConflict) =>
        ChiefJustice && separateAppointment && !(CaseRecusal && personalConflict);
    public System.Collections.Immutable.ImmutableArray<PortfolioChange> Changes { get; private set; } = [];

    public ChancellorTenure Fork()
    {
        var copy = (ChancellorTenure)MemberwiseClone();
        copy.Court = Court.Fork();
        copy.Spirit = Spirit.Fork();
        return copy;
    }

    public bool AcceptChiefOffice(bool separatelyQualified, bool confirmed, bool recusal)
    {
        if (!Incumbent || ChiefJustice || !separatelyQualified || !confirmed || !recusal) return false;
        ChiefJustice = true;
        CaseRecusal = recusal;
        return true;
    }

    public bool NeedsSignature(Instrument subject)
    {
        var revision = Changes.LastOrDefault(e => e.Subject == subject && e.At <= Minute);
        return revision?.RequiresSignature ?? subject switch
        {
            Instrument.ReliefReview => Terms.Authority != AuthorityClause.Limited,
            Instrument.LocalTakeover => Terms.Authority == AuthorityClause.Responsible,
            Instrument.FinanceMinister => Terms.Authority == AuthorityClause.Executive,
            _ => false
        };
    }

    public bool AmendScope(PortfolioChange law, bool legallyEnacted)
    {
        if (!legallyEnacted || law.At < Minute || law.Subject is not (Instrument.ReliefReview or Instrument.LocalTakeover or Instrument.FinanceMinister)
            || Changes.Any(c => c.Subject == law.Subject && c.At >= law.At)) return false;
        Changes = Changes.Add(law);
        return true;
    }

    public bool ProposeDismissal(bool emperor)
    {
        if (!Incumbent || Reigned || !emperor || Requested != null) return false;
        Requested = Minute;
        return true;
    }

    public bool Report(bool explanation, bool handedOver)
    {
        if (Terms.Removal != RemovalClause.Report || Requested == null || Reported != null ||
            !(explanation && handedOver)) return false;
        Reported = Minute;
        return true;
    }

    public bool Confirm(bool validHouseApproval)
    {
        if (Terms.Removal != RemovalClause.Confirm || Requested == null || Confirmed != null ||
            !validHouseApproval) return false;
        Confirmed = Minute;
        return true;
    }

    public bool OrderDismissal(long effective)
    {
        if (!Incumbent || Reigned || Requested == null || DismissalAt != null || effective < Minute ||
            Terms.Removal == RemovalClause.Report && Reported == null ||
            Terms.Removal == RemovalClause.Confirm && Confirmed == null) return false;
        DismissalAt = effective;
        if (effective == Minute) Court.Vacate(true);
        return true;
    }

    public bool Succeed(bool successionEffective, bool sovereignPower)
    {
        if (!successionEffective || !sovereignPower || Reigned || DismissalAt > Minute) return false;
        if (Incumbent)
        {
            if (Terms.Succession == SuccessionClause.Leave) Court.Vacate(false);
            else if (Terms.Succession == SuccessionClause.Interim) TransferAt = checked(Minute + 30L * Day);
        }
        Court.Accede(Power.All);
        return true;
    }

    public void AdvanceTo(long target)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(target, Minute);
        if (DismissalAt is long fired && Minute < fired && fired <= target)
        {
            Court.AdvanceTo(fired);
            Court.Vacate(true);
        }
        if (TransferAt is long end && Minute < end && end <= target)
        {
            Court.AdvanceTo(end);
            Court.Vacate(false);
        }
        Court.AdvanceTo(target);
    }
}
