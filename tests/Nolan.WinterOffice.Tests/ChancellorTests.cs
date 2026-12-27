using Nolan.Core.Winter.Office;
using static Nolan.Core.Winter.Office.ChancellorTrialData;
using static Nolan.Core.Winter.Office.ChancellorAmendment;


internal static partial class Program
{
    private static void CentralAmendment()
    {
        var request = new ChancellorAmendment(Usual, true, true, Opening);
        Check(!request.Submit(false) && request.Submit(false, true) && request.WrittenPermission);
        Check(!request.Vote(Present(23), 21, 3) && request.Central.IsEmpty);
        Check(request.Vote(Present(23), 23, 0) && request.Decision == CentralDecision.NoQuorum);
        Check(!request.BreakTie(true) && !request.Sign() && request.RetryAt == null && request.Until == null);
        var abstain = new ChancellorAmendment(Usual, true, false, Opening);
        Check(abstain.Submit(true) && abstain.Vote(Present(24), 0, 0));
        Check(abstain.Decision == CentralDecision.Abstention && !abstain.BreakTie(true));
        var tie = new ChancellorAmendment(Usual, true, false, Opening);
        Check(tie.Submit(true) && tie.Vote(Present(24), 12, 12) && tie.Decision == CentralDecision.Tie);
        Check(!tie.Submit(true) && !tie.DecideWhiteElm());
        var negative = tie.Fork();
        Check(tie.BreakTie(true) && !tie.BreakTie(false) && tie.Until != null && tie.Approvals == 0);
        Check(negative.BreakTie(false) && negative.RetryAt != null && !negative.Submit(true));
        var reject = new ChancellorAmendment(Usual, true, true, Opening);
        Check(reject.Submit(true) && reject.Vote(Present(24), 11, 12));
        Check(reject.Decision == CentralDecision.Rejected && reject.Until == null);
        long may = DecreeSession.At(new(1034, 5, 15)) + 9 * 60;
        Check(reject.RetryAt == may);
        reject.AdvanceTo(may - 1);
        Check(!reject.Submit(true));
        reject.AdvanceTo(may);
        Check(reject.Submit(true) && reject.Vote(Present(24), 12, 11));
        Check(reject.Central.Length == 2 && reject.Central.All(c => c.Version == Usual.Version && c.Seats == 46));
    }

    private static void TwentyBallots()
    {
        var vote = Passed();
        Check(!vote.DecideCity(Capital, 55, 45));
        Check(vote.AddressConflict(SpeakerAction.SpeakAndLeave) && !vote.AddressConflict(SpeakerAction.Withdraw));
        Cities(vote, false);
        Check(vote.Approvals == 13 && vote.KnownApprovals == 13 && vote.Votes.Count == 19);
        Check(vote.Administered(1) && vote.Administered(2) && vote.Votes[1].Approved && vote.Votes[2].Approved);
        Check(!vote.DecideCity(WhiteElm, 60, 0) && !vote.Sign());
        var half = vote.Fork();
        Check(half.Negotiate(CityApproach.Consult, true) && half.DecideWhiteElm() && !half.DecideWhiteElm());
        Check(half.Votes[WhiteElm] is { Yes: 50, No: 42, Abstention: 8, Approved: false });
        Check(!half.Negotiate(CityApproach.Promise, true) && !half.Sign());
        var stay = vote.Fork();
        Check(stay.DecideWhiteElm() && stay.Votes[WhiteElm].Abstention == 10);
        Check(vote.Negotiate(CityApproach.Promise, true) && vote.PromiseAt != null && vote.DecideWhiteElm());
        Check(vote.Votes[WhiteElm] is { Yes: 52, Approved: true, Abstention: 6 });
        Check(vote.Approvals == 14 && vote.KnownApprovals == 13 && !vote.Sign() && !vote.Seal());
        var beforeTelegram = vote.Fork(617);
        beforeTelegram.AdvanceTo(vote.Minute + 359);
        Check(!beforeTelegram.Sign() && !beforeTelegram.DecideWhiteElm());
        beforeTelegram.AdvanceTo(vote.Minute + 360);
        Check(beforeTelegram.KnownApprovals == 14 && beforeTelegram.Sign() && !beforeTelegram.Sign());
        Check(!beforeTelegram.Promulgate(beforeTelegram.Minute) && beforeTelegram.Seal());
        long due = beforeTelegram.Minute + 3 * AdministrativeDesk.Day;
        Check(!beforeTelegram.Promulgate(beforeTelegram.Minute - 1) && beforeTelegram.Promulgate(due));
        beforeTelegram.AdvanceTo(due - 1);
        Check(!beforeTelegram.InForce);
        Throws<InvalidOperationException>(() => Government(beforeTelegram));
        beforeTelegram.AdvanceTo(due);
        var tenure = Government(beforeTelegram);
        Check(tenure.Incumbent && tenure.Accession == due && tenure.PromiseAt == vote.PromiseAt);
        Check(tenure.Court.Trust[Observer.House] == 51 && vote.Signed == null);
        Check(!Passed(speaker: false).AddressConflict(SpeakerAction.Preside));
    }

    private static void LocalClosure()
    {
        var suspended = Ready(true);
        Check(!suspended.CanMeet(WhiteElm) && suspended.Votes.Count == 13 && suspended.Approvals == 13);
        Check(!suspended.DecideCity(14, 99, 0, true) && !suspended.DecideWhiteElm());
        var reopened = suspended.Fork();
        Check(reopened.SetCity(14, true, false) && !reopened.DecideCity(14, 90, 0, true));
        Check(reopened.DecideCity(14, 50.01m, 49) && !reopened.DecideCity(14, 0, 99));
        Check(reopened.SetCity(14, true, true) && reopened.Approvals == 14);
        long expiry = suspended.Until!.Value;
        suspended.AdvanceTo(expiry - 1);
        Check(!suspended.RouteClosed && !suspended.Sign());
        suspended.AdvanceTo(expiry);
        Check(suspended.RouteClosed && !suspended.SetCity(WhiteElm, false, false));
        var other = suspended.Fork(100);
        other.AdvanceTo(expiry + 200 * AdministrativeDesk.Day);
        Check(other.RouteClosed && !other.Submit(true) && other.RetryAt == null && !other.Sign());
        reopened.AdvanceTo(expiry);
        Check(!reopened.RouteClosed && reopened.Sign());
    }

    private static void LobbyCheckpoint()
    {
        var vote = Ready();
        Check(!vote.Negotiate(CityApproach.Lobby, false) && vote.Points == 12);
        var samples = Enumerable.Range(0, 64).Select(i => vote.Fork((ulong)i)).ToArray();
        foreach (var trial in samples)
        {
            Check(trial.Negotiate(CityApproach.Lobby, true) && trial.Points == 8 && trial.LobbyRolls == 1);
            var changedSeed = trial.Fork(32);
            Check(!changedSeed.Negotiate(CityApproach.Lobby, true) && changedSeed.WhiteElmYes == trial.WhiteElmYes);
            Check(changedSeed.DecideWhiteElm() && changedSeed.Votes[WhiteElm].Approved == (trial.WhiteElmYes > 50));
            Check(changedSeed.LobbyRolls == 1 && changedSeed.Points == 8 && changedSeed.PromiseAt == null);
        }
        Check(samples.Any(v => v.WhiteElmYes == 48) && samples.Any(v => v.WhiteElmYes == 52));
        Check(vote.Approach == null && vote.LobbyRolls == 0);
        vote.AdvanceTo(vote.Until!.Value - 60);
        Check(!vote.Negotiate(CityApproach.Promise, true) && vote.PromiseAt == null);
    }

    private static void FirstTerm()
    {
        var clash = Usual with { Authority = AuthorityClause.Responsible, Removal = RemovalClause.Crown };
        Throws<ArgumentException>(() => Passed(clash));
        Check(!(clash with { Removal = RemovalClause.Report, Selection = SelectionClause.Crown }).Compatible(false));
        foreach (var method in Enum.GetValues<SelectionClause>())
        {
            var post = Seated(Usual with { Selection = method }, speaker: false);
            Check(post.Incumbent && post.OfficeExists && !post.Court.Links.CouncilSpeaker);
            Check(!post.Court.BadEndingLocked && post.Court.Inspect(true) == WithdrawalBlock.NoMandate);
            Check(post.Court.Desk.Mandate.ChangeDecree(false).StatutoryPost && !post.ChiefJustice);
            Check(!post.AcceptChiefOffice(false, true, true) && !post.AcceptChiefOffice(true, false, true));
            Check(!post.AcceptChiefOffice(true, true, false) && post.AcceptChiefOffice(true, true, true));
            Check(post.CaseRecusal && !post.CanSitInCase(true, true) && !post.AcceptChiefOffice(true, true, true));
            Check(!post.CanSitInCase(false, false) && post.CanSitInCase(true, false));
        }
        var limited = Seated(Usual with { Authority = AuthorityClause.Limited });
        Check(!limited.NeedsSignature(Instrument.ReliefReview) && !limited.Court.Desk.Mandate.CanSign("winter"));
        Check(!limited.AmendScope(new(limited.Minute, Instrument.Appointment, true), true));
        Check(!limited.AmendScope(new(limited.Minute, Instrument.ReliefReview, true), false));
        Check(limited.AmendScope(new(limited.Minute + AdministrativeDesk.Day, Instrument.ReliefReview, true), true));
        Check(!limited.NeedsSignature(Instrument.ReliefReview));
        limited.AdvanceTo(limited.Minute + AdministrativeDesk.Day);
        Check(limited.NeedsSignature(Instrument.ReliefReview));
        Check(limited.AmendScope(new(limited.Minute + AdministrativeDesk.Day, Instrument.ReliefReview, false), true));
        limited.AdvanceTo(limited.Minute + AdministrativeDesk.Day);
        Check(!limited.NeedsSignature(Instrument.ReliefReview));
    }

    private static void RemovalProcedure()
    {
        foreach (var removal in Enum.GetValues<RemovalClause>())
        {
            var post = Seated(Usual with { Removal = removal });
            Check(!post.OrderDismissal(post.Minute) && !post.ProposeDismissal(false) && post.ProposeDismissal(true));
            if (removal != RemovalClause.Crown) Check(!post.OrderDismissal(post.Minute));
            if (removal == RemovalClause.Report)
                Check(!post.Report(false, true) && !post.Report(true, false) && post.Report(true, true));
            if (removal == RemovalClause.Confirm) Check(!post.Confirm(false) && post.Confirm(true));
            long effective = post.Minute + 2 * AdministrativeDesk.Day;
            Check(post.OrderDismissal(effective) && !post.Succeed(true, true));
            post.AdvanceTo(effective - 1);
            Check(post.Incumbent && !post.Court.BadEndingLocked);
            post.AdvanceTo(effective);
            Check(!post.Incumbent && post.OfficeExists && post.Court.LostAt == effective);
            Check(post.Court.LostBy == OfficeLoss.Dismissal && post.Court.Take(CrisisPath.ConveneCouncil));
            Check(post.Succeed(true, true) && post.Court.BadEndingLocked && post.Court.Desk.Chair);
            Check(post.Court.LostAt == effective && post.Court.Desk.Mandate.CrownRights == Power.All);
        }
    }

    private static void ThronePower()
    {
        foreach (var rule in Enum.GetValues<SuccessionClause>())
        {
            var post = Seated(Usual with { Succession = rule });
            Check(!post.Succeed(false, true) && !post.Succeed(true, false) && post.Incumbent);
            Check(post.Succeed(true, true) && !post.Succeed(true, true));
            Check(post.Incumbent == (rule != SuccessionClause.Leave));
            Check(!post.Court.BadEndingLocked && post.Court.Desk.Mandate.CrownRights == Power.All);
            Check(!post.Court.InCrisis && post.Court.LostBy == null);
            if (rule == SuccessionClause.Interim)
            {
                long expiry = post.TransferAt!.Value;
                post.AdvanceTo(expiry - 1);
                Check(!post.Court.BadEndingLocked && post.Incumbent);
                post.AdvanceTo(expiry);
                Check(!post.Court.BadEndingLocked && post.Court.Desk.Chair && !post.Incumbent && !post.Court.InCrisis);
            }
        }
        var real = Seated();
        Throws<ArgumentException>(() => real.Court.Desk.Mandate.Succeed(true, Power.None));
        Check(real.Succeed(true, true) && !real.Incumbent && !real.Court.BadEndingLocked);
    }
}
