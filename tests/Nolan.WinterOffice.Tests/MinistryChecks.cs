using Nolan.Core.Winter.Office;
using static Nolan.Core.Winter.Office.ChancellorTrialData;

internal static partial class Program
{
    private static void MinistryBasis()
    {
        foreach (var law in Enum.GetValues<GoverningBasis>())
        {
            var office = new WinterGovernment(law);
            bool senior = law is GoverningBasis.Executive or GoverningBasis.Cabinet;
            Check(office.Basis == law && office.Can(MinistryTask.Coordination));
            Check(office.Can(MinistryTask.Process) == (law != GoverningBasis.Decree));
            Check(office.Can(MinistryTask.NationalStandard) == senior);
            Check(office.Can(MinistryTask.DomesticProgramme) == (law == GoverningBasis.Cabinet));
            Check(office.Can(MinistryTask.Procurement) && office.Can(MinistryTask.CourtRecords));
            foreach (var task in new[] { MinistryTask.Appropriate, MinistryTask.RewriteLaw,
                MinistryTask.Takeover, MinistryTask.CommandArmy, MinistryTask.DecideCase })
                Check(!office.Can(task));
            Check(office.Route(BillKind.Ordinary) == (senior ? Filing.Government : Filing.Crown));
            Check(office.Route(BillKind.DesignatedReform) == (law == GoverningBasis.Executive ?
                Filing.ByLeave : senior ? Filing.Government : Filing.Crown));
            Check(office.Route(BillKind.Constitution) == Filing.None);
            var bill = new MinistryBill(office, BillKind.DesignatedReform);
            Check(!bill.Submit(office.Route(bill.Kind)) && bill.FileNeeds(false) && bill.Prepare(true));
            if (law == GoverningBasis.Executive)
                Check(!bill.Submit(Filing.ByLeave) && !bill.Submit(Filing.Government, true));
            Check(bill.Submit(office.Route(bill.Kind), true) && !bill.Submit(office.Route(bill.Kind), true));
            Check(bill.Agenda.Open() && !bill.Schedule() && bill.Schedule(true));
        }
        var changed = new WinterGovernment(GoverningBasis.Executive);
        var before = new MinistryBill(changed, BillKind.Ordinary);
        Check(before.FileNeeds(true) && before.Prepare(true));
        var post = changed.Post!;
        Check(post.ProposeDismissal(true) && post.Confirm(true) && post.OrderDismissal(post.Minute + 1));
        Check(changed.Can(MinistryTask.NationalStandard));
        changed.AdvanceTo(changed.Minute + 1);
        Check(!changed.Can(MinistryTask.NationalStandard) && !before.Submit(Filing.Government));
    }

    private static void TwoContracts()
    {
        var government = new WinterGovernment(GoverningBasis.Decree);
        var pilot = new ContractPilot(government, TrialAuthority.NationalFundingRejected);
        const PilotTown a = PilotTown.Dorlin, b = PilotTown.Wittingen;
        Check(!pilot.TryLocal(a, true, true, 80, true, true));
        Check(!pilot.TryLocal(a, false, true, 80, true));
        Check(!pilot.TryLocal(a, true, false, 80, true));
        Check(!pilot.TryLocal(a, true, true, 79, true) && pilot.Contracts.Count == 0);
        Check(pilot.TryLocal(a, true, true, 80, true) && !pilot.TryLocal(a, true, true, 80, true));
        Check(!pilot.Unlocked && !pilot.Start(Executive.Emperor, true));
        Check(pilot.TryLocal(b, true, true, 60, true) && pilot.Unlocked && pilot.OccupiedSlots == 0);
        var contracts = pilot.Contracts;
        government.AdvanceTo(government.Minute + Days(120));
        Check(!pilot.Start(Executive.Princess, true) && !pilot.Start(Executive.Emperor, false));
        Check(pilot.OccupiedSlots == 0 && pilot.Contracts == contracts);
        Check(pilot.Start(Executive.Emperor, true) && !pilot.Start(Executive.Emperor, true));
        Check(pilot.OccupiedSlots == 1 && pilot.Contracts == contracts);
        var ban = new ContractPilot(government, TrialAuthority.LocalBan);
        Check(!ban.TryLocal(a, true, true, 500, true) && !ban.TryLocal(b, true, true, 500, true));
        var earlier = new ContractPilot(government, TrialAuthority.NationalFundingRejected);
        earlier.InheritDecision();
        Check(earlier.TryLocal(a, true, true, 80, true) && earlier.TryLocal(b, true, true, 60, true));
        Check(earlier.Unlocked && !earlier.Start(Executive.Emperor, true));
        var loss = new ContractPilot(government, TrialAuthority.NationalFundingRejected);
        Check(loss.TryLocal(a, true, true, 80, true) && loss.TryLocal(b, true, true, 60, false));
        Check(!loss.Unlocked && loss.Contracts[a].Effective && loss.Contracts[b] is { Effective: false, Spent: 60 });
    }

    private static void SingleAgenda()
    {
        var government = new WinterGovernment(GoverningBasis.Executive);
        var bill = new MinistryBill(government, BillKind.Treasury);
        var book = bill.Agenda;
        Check(!book.ScheduleCrown() && book.Open() && !book.Open() && book.Remaining == 3);
        Check(!bill.Schedule() && bill.FileNeeds(true) && bill.Prepare(true) && bill.Submit(Filing.Government));
        Check(government.Court.Cabinet.Convene(Sitting.Council, true) && book.Remaining == 3);
        Check(!book.Petition(CourtAction.Amend, true, true) && !book.Petition(CourtAction.Publish, true));
        Check(book.Petition(CourtAction.Publish, true, disclosed: true));
        Check(book.Petition(CourtAction.Defer, false) && !book.Petition(CourtAction.Defer, true));
        Check(book.ScheduleCrown() && !book.Negotiate(true) && !bill.Schedule());
        Check(bill.Schedule(true) && !bill.Schedule(true) && book.Remaining == 1);
        Check(book.Docket.Length == 3 && book.Extraordinary.Length == 1 && government.Court.Desk.PoliticalPoints == 16);
        var tie = OfficeRoll.Winter(HouseQuestion.Ordinary, House);
        Check(!bill.Hear(OfficeRoll.Winter(HouseQuestion.RemoveGovernment, House)));
        Check(bill.Hear(tie) && !bill.Hear(tie) && !bill.Sign(true));
        Check(tie.DecideTie(true) && !tie.DecideTie(false));
        Check(!bill.Sign(false) && bill.Sign(true) && !bill.Sign(true) && !bill.Transfer(2000));
        government.AdvanceTo(bill.EffectiveAt!.Value - 1);
        Check(!bill.Effective && !bill.Transfer(2000));
        government.AdvanceTo(government.Minute + 1);
        Check(bill.Effective && bill.Authorized == 2000 && bill.Transferred == 0);
        Check(bill.Transfer(1999) && bill.Transferred == 1999);
        Check(bill.Transfer(2000) && bill.Transferred == 2000 && !bill.Transfer(1));
    }

    private static void MinisterTerm()
    {
        foreach (var law in Enum.GetValues<GoverningBasis>())
        {
            var office = new WinterGovernment(law);
            Check(office.MayAskBrandt && !office.ResignByEvent() && !office.Investigate(true));
            var paid = office.Paid;
            long date = office.ContractAt;
            Check(office.HoldBalance() && !office.HoldBalance() && office.Order!.Dissent.Contains(Ministry.Finance));
            Check(office.Order!.Transferred == (law == GoverningBasis.Limited));
            Check(!office.Investigate(false) && office.Investigate(true) && !office.ResignByEvent());
            office.AdvanceTo(office.Order.DueAt!.Value - 1);
            Check(office.Order.State == OrderState.InForce);
            office.AdvanceTo(office.Minute + 1);
            Check(office.Order.State == OrderState.Completed && office.ResignByEvent() && !office.ResignByEvent());
            Check(office.OpenedInquiry.HasValue && office.Paid == paid && office.ContractAt == date);
            Check(!office.MayAskBrandt && office.AuditDays == 6 && !office.FillFinance(true, false, true, true));
            if (law == GoverningBasis.Cabinet)
                Check(!office.FillFinance(false, true, true, true) && !office.FillFinance(true, true, true, false));
            if (law == GoverningBasis.Executive)
                Check(!office.FillFinance(false, true, true, true) && !office.FillFinance(true, true, false, true));
            bool independent = law is GoverningBasis.Decree or GoverningBasis.Limited;
            Check(office.FillFinance(!independent, true, true, true) && !office.FillFinance(true, true, true, true));
            Check(office.Paid == paid && office.ContractAt == date && office.OpenedInquiry.HasValue);
        }
    }

    private static int Traverse(Func<string[], ReformView> start, params string[] path)
    {
        var state = start(path);
        Check(state.History.Length == path.Length && state.Title.Length is > 0 and <= 20);
        Check(state.Detail.Length is > 0 and <= 142 && state.Choices.Length <= 4);
        Check(state.Choices.All(c => c.Label.Length is > 0 and <= 30));
        Check(path.Length < 21 && state.Choices.DistinctBy(c => c.Id).Count() == state.Choices.Length);
        if (state.Choices.Length == 0) return 1;
        return state.Choices.Sum(c => Traverse(start, [.. path, c.Id]));
    }

    private static void MinistryPlay()
    {
        int ends = Traverse(WinterOffice.GovernmentCase);
        Console.WriteLine($"Ministry endings {ends}");
        Check(ends > 80);
        Check(WinterOffice.GovernmentCase("executive", "agenda", "council", "crown", "temporary").Detail.Contains("余 1 点"));
        Throws<ArgumentException>(() => WinterOffice.GovernmentCase("decree", "pilot", "earlier", "both", "start"));
        Throws<ArgumentException>(() => WinterOffice.GovernmentCase("cabinet", "staff", "order", "leave", "appoint", "appoint"));
    }
}
