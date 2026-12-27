using Nolan.Core.Winter.Office;
using static Nolan.Core.Winter.Office.ChancellorTrialData;
using static Nolan.Core.Winter.Office.DocumentStep;

internal static partial class Program
{
    private const int FullDay = AdministrativeDesk.Day;

    private static void SignatureLawDate()
    {
        var file = ReadyDocument();
        Check(file.Tenure.Court.SecondFocusEnabled && file.Approve(true, true));
        long when = file.LegalDate + 67;
        Check(file.Tenure.AmendScope(new(when, Instrument.ReliefReview, false), true));
        var rejected = file.Fork();
        Check(rejected.Decide(false));
        rejected.AdvanceTo(when + 1);
        Check(rejected.Stage == Objection && rejected.Stamps.Single().Result == Disposition.Refused);
        file.AdvanceTo(when - 1);
        Check(file.CanAct && file.NeedsSignature && file.EffectiveAt == null);
        file.AdvanceTo(when + 11 * FullDay);
        Check(file.Stamps.Single().Result == Disposition.NotRequired && !file.NeedsSignature);
        Check(file.EffectiveAt == when && file.PaidAt == when + 10 * FullDay);
        Check(file.Rolls == 0 && !file.Decide(true) && !file.SystemReview(ResponseMode.Automatic));
    }

    private static void FocusAndEffect()
    {
        var original = Seated();
        var order = new ChancellorDocument(original, PolicyStart);
        Check(!order.Completed && order.ActiveSlots == 1 && !order.Present());
        order.AdvanceTo(order.CompletedAt - 1);
        Check(order.ActiveSlots == 2 && !order.Completed && !order.Decide(true));
        order.AdvanceTo(order.CompletedAt);
        Check(order.Completed && order.ActiveSlots == 1 && order.SecondaryDays == 20 && order.FocusCost == 1.8m);
        Check(order.Present() && order.Decide(false) && !order.Present());
        Check(order.DueAt == null && order.EffectiveAt == null && !order.EligibilityChanged);
        Check(order.Shelve() && !order.Shelve());
        order.AdvanceTo(order.CompletedAt + 20 * FullDay);
        Check(order.SecondaryDays == 40 && order.ActiveSlots == 0 && order.FocusCost == 2.2m);
        Check(order.Stage == Objection && order.Stamps.Length == 1 && !order.Tenure.Court.BadEndingLocked);
        Check(order.Approve(true, true) && !order.EligibilityChanged && !order.Negotiate());
        Check(order.Negotiate(true) && order.EligibilityChanged && order.Stamps.Length == 2);
        Check(order.DueAt == order.Minute + 10 * FullDay && order.FocusCost == 2.2m);
        Check(original.Minute < PolicyStart && original.Court.Trust[Observer.Crown] == 50);
    }

    private static void TwoModes()
    {
        var group = ReadyDocument();
        var first = group.Fork();
        Check(first.SystemReview(ResponseMode.Automatic) && first.Rolls == 0);
        Check(first.Stage == Authorized && first.Stamps.Single() is
            { Result: Disposition.Signed, Actor: Executive.Princess, Player: false });
        Check(!first.SystemReview(ResponseMode.Contested) && !first.Decide(false) && !first.Impose());
        Check(!group.SystemReview(ResponseMode.Personal) && group.Rolls == 0);
        var trials = Enumerable.Range(0, 64).Select(i => group.Fork((ulong)i)).ToArray();
        foreach (var copy in trials)
        {
            Check(copy.SystemReview(ResponseMode.Contested) && copy.Rolls == 1);
            var restored = copy.Fork(111);
            Check(!restored.SystemReview(ResponseMode.Automatic) && !restored.SystemReview(ResponseMode.Contested));
            Check(copy.Stamps.SequenceEqual(restored.Stamps) && restored.Rolls == 1);
        }
        Check(trials.Any(a => a.Stage == Objection) && trials.Any(a => a.Stage == Authorized));
        Check(group.Rolls == 0 && group.Stamps.IsEmpty);
        var limited = ReadyDocument(office: Seated(Usual with { Authority = AuthorityClause.Limited }));
        Check(!limited.NeedsSignature && limited.Stamps.Single().Result == Disposition.NotRequired);
        Check(!limited.Decide(false) && !limited.SystemReview(ResponseMode.Automatic) && !limited.Impose());
        var absent = ReadyDocument(office: Seated(promise: false));
        Check(absent.SystemReview(ResponseMode.Automatic) && absent.Approve(true, true));
        absent.AdvanceTo(absent.LegalDate);
        Check(absent.EligibilityChanged && absent.BrokenPromise == null);
    }

    private static void PersonalDecision()
    {
        var file = ReadyDocument();
        Check(!file.Revise(true) && file.Convene() && !file.Convene());
        Check(file.Explain() && !file.Explain() && file.Trust[Observer.House] == 52);
        Check(file.Trust[Observer.Crown] == 50 && file.Trust[Observer.Ministries] == 50);
        Check(file.RequestEvidence() && !file.ReceiveEvidence(true) && file.Stamps.IsEmpty);
        Check(!file.Decide(true) && !file.Impose() && !file.RequestRevision());
        file.AdvanceTo(file.Minute + FullDay);
        Check(!file.ReceiveEvidence(false) && file.ReceiveEvidence(true) && !file.RequestEvidence());
        Check(file.RequestRevision() && !file.Revise(false) && file.Revise(true));
        Check(file.Stage == Presented && file.Edition == 2 && file.Text == ReliefText.LocalRuling);
        Check(!file.RequestRevision() && file.Decide(true) && file.Stamps.Single().Player);
        Check(file.Approve(true, true));
        file.AdvanceTo(file.LegalDate);
        Check(!file.EligibilityChanged && file.BrokenPromise == false && file.Trust[Observer.Ministries] == 51);
        Check(file.DueAt == file.LegalDate + 10 * FullDay && file.Rolls == 0);
    }

    private static void DisputedOrder()
    {
        var poor = ReadyDocument(priorExpenditure: 36);
        Check(poor.Decide(false) && !poor.CanForce && !poor.Impose() && poor.Prestige == 39);
        Check(poor.Revise(true) && poor.Decide(true) && poor.Prestige == 39);
        Check(poor.Stamps[0].Edition == 1 && poor.Stamps[1].Edition == 2);
        Check(poor.Stamps[0].Text == ReliefText.CentralRuling && poor.Stamps[1].Text == ReliefText.LocalRuling);
        var order = ReadyDocument(priorExpenditure: 35);
        Check(order.Decide(false) && order.CanForce && order.Impose());
        Check(order.Stamps is [{ Result: Disposition.Refused }, { Result: Disposition.Imposed }]);
        Check(order.Prestige == 0 && !order.Impose() && !order.Revise(true));
        Check(!order.Tenure.Court.InCrisis && order.Tenure.Incumbent && order.Trust[Observer.Crown] == 48);
        Check(order.Approve(false, true) && !order.Approve(false, true));
        order.AdvanceTo(order.LegalDate + FullDay);
        Check(!order.EligibilityChanged && order.DueAt == null && order.Trust[Observer.Ministries] == 50);
        Check(order.Approve(true, false) && order.EffectiveAt == order.Minute && order.BrokenPromise == true);
        Check(order.DueAt == order.Minute + 10 * FullDay && !order.Approve(true, true));
        Check(!order.Tenure.Court.BadEndingLocked && order.Trust[Observer.House] == 50);
    }

    private static void CashShortfall()
    {
        var order = ReadyDocument(cash: 1999);
        Check(order.SystemReview(ResponseMode.Automatic) && order.Approve(true, false));
        order.AdvanceTo(order.LegalDate);
        Check(order.EffectiveAt == null && order.Approve(false, true) && order.DueAt != null);
        var before = order.Fork();
        long due = order.DueAt!.Value;
        order.AdvanceTo(due - 1);
        Check(order.Relief.Transferred == 0 && order.Payable == 0);
        order.AdvanceTo(due);
        Check(order.Relief.Transferred == 1999 && order.Cash == 0 && order.Payable == 1 && order.PaidAt == null);
        order.AdvanceTo(due + 61);
        Check(!order.ReceiveCash(1.01m) && order.ReceiveCash(1) && !order.ReceiveCash(1));
        Check(order.PaidAt == due + 61 && order.Payable == 0 && order.Relief.Transferred == 2000);
        order.AdvanceTo(due + 300);
        Check(order.Transfers.Length == 2 && order.Transfers[0].At == due && order.Transfers[1].At == due + 61);
        Check(before.ReceiveCash(1));
        before.AdvanceTo(due + 300);
        Check(before.PaidAt == due && before.Transfers.Single().Amount == 2000);
        Check(before.FocusCost == order.FocusCost && before.Trust[Observer.Ministries] == 49);
    }

    private static void PactContinuity()
    {
        var order = ReadyDocument(joint: true);
        Check(order.Dependence.Assignment(ChancellorDocument.Project) == 12 && order.Dependence.Overall == 12);
        Check(order.Approve(true, true) && order.Decide(false) && order.Impose() && order.NeedsConference);
        order.AdvanceTo(order.LegalDate);
        Check(order.EffectiveAt == null && order.Dependence.Department(Ministry.Finance) == 0);
        var replace = order.Fork();
        Check(order.Coordinate(false) && !order.Coordinate(true) && order.Dependence.Overall == 12);
        Check(replace.Coordinate(true) && replace.Dependence.Overall == 10);
        Check(replace.EffectiveAt == order.EffectiveAt + 2 * FullDay && replace.ReassignedAt == replace.EffectiveAt);
        Check(replace.Dependence.Department(Ministry.Finance) == 0 && replace.Prestige == order.Prestige);
    }

    private static void ThreeInheritedFiles()
    {
        var direction = ReadyDocument(present: false);
        var open = new DocumentInheritance(direction);
        Check(open.Read().CanStillChoose && open.Supplement(DetailOfFile.CheckBalance));
        var pen = open.TakePen()!;
        Check(pen.Present() && pen.Decide(false) && open.TakePen() == null && direction.Stamps.IsEmpty);
        var signed = ReadyDocument();
        long monthEnd = signed.CompletedAt + 30 * FullDay;
        signed.AdvanceTo(monthEnd);
        Check(signed.Decide(true) && signed.Approve(true, true));
        signed.AdvanceTo(monthEnd + 10 * FullDay);
        var archive = new DocumentInheritance(signed);
        Check(archive.TakePen() == null && archive.Supplement(DetailOfFile.ConsultCity));
        Check(!archive.Supplement(DetailOfFile.ExplainRefusal) && !archive.Read().CanStillChoose);
        archive.AdvanceTo(monthEnd - 1);
        Check(archive.Read().Stamps.IsEmpty && archive.Read().EffectiveAt == null && archive.Read().Paid == 0);
        archive.AdvanceTo(monthEnd);
        Check(archive.Read().Stamps.Single().At == monthEnd && archive.Read().EffectiveAt == monthEnd);
        Check(archive.TakePen() == null && archive.Read().Paid == 0);
        var enacted = new DocumentInheritance(signed, true);
        enacted.AdvanceTo(signed.Minute);
        Check(enacted.Read().Paid == 2000 && enacted.Read().Stamps.IsEmpty && enacted.Read().EffectiveAt == monthEnd);
        Check(enacted.TakePen() == null && !enacted.Supplement(DetailOfFile.FileEvidence));
        var forced = ReadyDocument();
        Check(forced.Decide(false) && forced.Impose() && forced.Approve(true, true));
        forced.AdvanceTo(forced.LegalDate + 10 * FullDay);
        var dossier = new DocumentInheritance(forced);
        Check(dossier.Supplement(DetailOfFile.ExplainRefusal) && !dossier.Supplement(DetailOfFile.ExplainRefusal));
        Check(dossier.Supplement(DetailOfFile.FileEvidence) && dossier.Read().Paid == 0 && dossier.TakePen() == null);
        dossier.AdvanceTo(forced.Minute);
        Check(dossier.Read().PrestigeCharged == 40 && dossier.Read().Paid == 2000);
        Check(dossier.Read().Stamps.SequenceEqual(forced.Stamps) && forced.Prestige == 35);
        Check(forced.Transfers.Length == 1 && forced.Trust[Observer.Crown] == 48);
    }
}
