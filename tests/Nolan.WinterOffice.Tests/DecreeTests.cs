using Nolan.Core.Winter.Office;
using static Nolan.Core.Winter.Office.Ministry;

internal static partial class Program
{
    private static readonly long OrderDay = DecreeSession.At(new(1035, 11, 23)) + 9 * 60;
    private static readonly WithdrawalOrder OldOrder = new(OrderDay, OrderDay + Days(2) + 67);

    private static DecreeSession Round(int prestige = 70, int trust = 30, bool rupture = true,
        bool speaker = true, WithdrawalOrder? history = null, bool caution = true, int points = 30)
    {
        var desk = new AdministrativeDesk([
            new("prior", Days(1), [], []) { Preexisting = true },
            new("talks", Days(3), [], ["prior"], Cost: 1) { Project = "grant" },
            new("file", Days(4), [Finance], [], Cost: 2) { Project = "grant" },
            new("other", Days(5), [Finance], []) { Project = "rail" },
            new("inquiry", Days(3), [], [], CrownInquiry: true)
        ], points, minute: OrderDay);
        var politics = new OfficePolitics();
        politics.IntroduceTension(new(1032, 2, 1), true);
        if (caution) Check(politics.BeginCaution(new(1033, 1, 1), true));
        if (rupture) Check(politics.Break(new(1035, 5, 2), true, true));
        politics.Apply(desk, new IrenaMandate().ChangeDecree(true), new(1035, 11, 23), true);
        Check(desk.Dependence.Open("grant", Finance));
        Check(desk.Dependence.Open("rail", Finance));
        var papers = new OfficeDossier("irena", [
            new("copy", "冬赈签收原件", "irena", 1, 2, RecordSource.Receipt, PoliticalInstruction: true),
            new("army", "军需原件", "irena", 1, 2, RecordSource.Treasury, Military: true),
            new("later", "军需续卷", "irena", 1, 2, RecordSource.CityList, Military: true),
            new("list", "财政常报", "irena", 1, 2, RecordSource.CityList)
        ]);
        Check(papers.Receive("copy", OrderDay, desk.Mandate));
        var cabinet = new Cabinet([
            new(Agenda.Relief, Proposal.AidFirst, Relief, Days(10)) { Project = "winter" },
            new(Agenda.PreserveRoll, Proposal.PreserveRecords, Finance, Days(10), Confirm: true) { Project = "grant" },
            new(Agenda.AdditionalBudget, Proposal.MoreFunding, Finance, Days(8), Escalation: Referral.Budget)
        ], []);
        cabinet.AdvanceTo(OrderDay);
        Check(cabinet.Convene(Sitting.Council, true));
        return new(desk, cabinet, papers, politics, new OfficeTrust(trust),
            new(speaker, false, true, true), prestige, history);
    }

    private static void WithdrawalRequirements()
    {
        Check(Round(rupture: false).Inspect(true) == WithdrawalBlock.Phase);
        Check(Round().Inspect(false) == WithdrawalBlock.Phase);
        Check(Round(prestige: 69).Inspect(true) == WithdrawalBlock.Prestige);
        Check(Round(trust: 31).Inspect(true) == WithdrawalBlock.Trust);
        var eligible = Round();
        Check(eligible.Inspect(true) == WithdrawalBlock.None && eligible.Desk.Chair && eligible.Order == null);
        Check(eligible.Petition("copy") && !eligible.Petition("copy"));
        Check(!eligible.Sign(true, eligible.Minute) && eligible.Inspect(true) == WithdrawalBlock.Trust);
        Check(eligible.Desk.PoliticalPoints == 30 && eligible.Prestige == 70);
        var blocked = Round();
        for (int i = 0; i < 4; i++)
            Check(blocked.Desk.Dependence.Record($"move{i}", 95, Finance, true, true, "grant"));
        Check(blocked.Inspect(true) == WithdrawalBlock.Dependence);
        Check(!blocked.Sign(true, blocked.Minute) && blocked.Desk.Chair && blocked.SecondFocusEnabled);
        Check(blocked.Desk.Dependence.Record("independent", 95, Finance, false, true, "grant"));
        Check(blocked.Inspect(true) == WithdrawalBlock.None && blocked.Desk.Chair);
        Check(blocked.Sign(true, blocked.Minute) && blocked.InCrisis && !blocked.SecondFocusEnabled);
        Check(!blocked.Sign(true, blocked.Minute) && blocked.Prestige == 70 && blocked.Desk.PoliticalPoints == 30);
        var chief = Round();
        chief.Desk.SetMandate(chief.Desk.Mandate.Appoint(true, Power.Chair));
        Check(chief.Inspect(true) == WithdrawalBlock.NoMandate && !chief.InCrisis);
        var successor = Round();
        successor.Desk.SetMandate(successor.Desk.Mandate.Succeed(true, Power.All));
        Check(!successor.Sign(true, successor.Minute) && !successor.InCrisis);
    }

    private static void PartialPowers()
    {
        var court = Round(trust: 75);
        var records = court.Papers;
        Check(records.Receive("army", OrderDay, court.Desk.Mandate));
        Check(!court.Limit(DecreeLimit.MilitaryRecords, false) && court.Limit(DecreeLimit.MilitaryRecords, true));
        Check(!court.Limit(DecreeLimit.MilitaryRecords, true) && court.SecondFocusEnabled && court.Desk.Chair);
        Check(!records.Receive("later", OrderDay, court.Desk.Mandate));
        Check(records.HasOriginal("army") && !records.CanUseOriginal("army", court.Desk.Mandate));
        Check(records.Receive("list", OrderDay, court.Desk.Mandate) && records.Evidence.HasFlag(RecordSource.Treasury));
        Check(!court.Limit(DecreeLimit.Coordination, true, "no-such"));
        Check(court.Limit(DecreeLimit.Report, true) && court.Cabinet.Adopt(Proposal.AidFirst, true, true, true));
        Check(court.Cabinet.ImperialCopy(Agenda.Relief) && court.Cabinet.Adopt(Proposal.PreserveRecords, true, true, true));
        Check(court.Limit(DecreeLimit.Signature, true, "grant"));
        Check(court.Cabinet.Item(Agenda.PreserveRoll) is { Transferred: true, Motion.Lead: Finance });
        Check(!court.Cabinet.Confirm(Agenda.PreserveRoll, true) && court.Cabinet.SignAtCourt(Agenda.PreserveRoll));
        Check(court.Desk.Start("file") == OfficeBlock.Authority && court.Desk.Start("other") == OfficeBlock.None);
        Check(court.Desk.Start("talks") == OfficeBlock.None);
        Check(court.Limit(DecreeLimit.Coordination, true, "grant") && court.Desk.Transferred("talks"));
        Check(court.Desk.ChairVacancies == 1 && court.SecondFocusEnabled && !court.InCrisis);
        Check(court.Inspect(true) == WithdrawalBlock.Trust && !court.Sign(true, court.Minute));
    }

    private static void TransferTiming()
    {
        var court = Round();
        Check(court.Desk.Start("talks") == OfficeBlock.None && court.Desk.Start("file") == OfficeBlock.None);
        Check(court.Cabinet.Adopt(Proposal.AidFirst, true, true, true));
        Check(court.Cabinet.Adopt(Proposal.PreserveRecords, true, true, true));
        Check(court.Cabinet.Adopt(Proposal.MoreFunding, true, true, false));
        Check(court.Sign(true, OldOrder.EffectiveAt) && !court.Petition("copy"));
        Check(!court.Limit(DecreeLimit.Report, true));
        court.AdvanceTo(OldOrder.EffectiveAt - 1);
        Check(court.Desk.Chair && court.Desk.Running("talks") && court.SecondFocusEnabled);
        var replay = court.Fork();
        court.AdvanceTo(OldOrder.EffectiveAt);
        Check(court.InCrisis && !court.SecondFocusEnabled && !court.Desk.Chair);
        Check(court.Desk.WorkMinutes("file") == Days(2) + 67 && court.Desk.Transferred("talks"));
        Check(court.Desk.CompletedAt("prior") == OrderDay && !court.Desk.Cancel("file"));
        Check(court.Cabinet.Item(Agenda.Relief) is { Transferred: false, State: OrderState.InForce });
        Check(court.Cabinet.Item(Agenda.PreserveRoll) is { Transferred: true, State: OrderState.AwaitingSignature });
        Check(court.Cabinet.Item(Agenda.AdditionalBudget) is { Transferred: true, State: OrderState.AwaitingDecision });
        Check(!court.Cabinet.ResolveReferral(Agenda.AdditionalBudget, true, false));
        Check(court.Cabinet.ResolveReferral(Agenda.AdditionalBudget, true, true));
        Check(!court.Cabinet.Confirm(Agenda.PreserveRoll, true) && !court.Cabinet.Convene(Sitting.Council, true));
        var later = OrderDay + Days(10);
        Check(court.AdvanceTo(later).Single().Motion.Agenda == Agenda.Relief);
        Check(court.AdvanceTo(later).IsEmpty && replay.AdvanceTo(later).Single().DueAt == later);
        Check(replay.InCrisis && replay.Desk.PoliticalPoints == 27 && court.Desk.PoliticalPoints == 27);
        Check(court.Desk.CompletedAt("file") == OrderDay + Days(4));
        Check(court.Desk.CompletedAt("talks") == OrderDay + Days(3));
        Check(court.Cabinet.SignAtCourt(Agenda.PreserveRoll) && !court.Cabinet.SignAtCourt(Agenda.PreserveRoll));
        Check(court.AdvanceTo(later + Days(11)).Single().DueAt == later + Days(10));
        Check(replay.Cabinet.State(Agenda.PreserveRoll) == OrderState.AwaitingSignature);
    }

    private static void HistoricalCrisis()
    {
        var court = Round(0, 100, false, history: OldOrder);
        Check(court.Inspect(true) == WithdrawalBlock.Decided && !court.Sign(true, court.Minute));
        Check(court.PrepareSupport() && !court.Petition("copy"));
        Check(court.Desk.Start("talks") == OfficeBlock.None && !court.Can(CrisisPath.ConveneCouncil));
        court.AdvanceTo(OldOrder.EffectiveAt - 1);
        Check(court.Desk.Chair && court.Order == OldOrder);
        court.AdvanceTo(OldOrder.EffectiveAt);
        Check(court.InCrisis && court.Order == OldOrder && !court.Desk.Chair);
        Check(court.BadEndingLocked && court.LostBy == OfficeLoss.Withdrawal && court.LostAt == OldOrder.EffectiveAt);
        Check(court.Papers.HasOriginal("copy") && !court.Papers.CanUseOriginal("copy", court.Desk.Mandate));
        Check(court.Papers.ReturnOriginal("copy") && !court.Papers.MayCitePolitically("copy"));
        Check(court.Papers.Receipt("copy") == OrderDay && !court.Papers.ReturnOriginal("copy"));
        Check(court.Papers.Titles.Single() == "冬赈签收原件" && !court.Papers.Receive("list", court.Minute, court.Desk.Mandate));
        Check(court.Take(CrisisPath.ConveneCouncil) && !court.Take(CrisisPath.ConveneCouncil));
        Check(court.Take(CrisisPath.CityStatement) && court.Take(CrisisPath.ParliamentaryAppeal));
        Check(!court.Take(CrisisPath.SendTestimony) && court.Take(CrisisPath.ReconstructFile));
        Check(court.Take(CrisisPath.SendTestimony) && court.Trust[Observer.House] == 51 && court.InCrisis);
        var outOfOffice = Round(speaker: false, history: OldOrder);
        outOfOffice.AdvanceTo(OldOrder.EffectiveAt);
        Check(!outOfOffice.Can(CrisisPath.ConveneCouncil) && !outOfOffice.Can(CrisisPath.CityStatement));
        Check(!outOfOffice.Can(CrisisPath.ParliamentaryAppeal) && outOfOffice.Take(CrisisPath.ContactColleague));
        outOfOffice.UpdateLinks(new(false, false, false, false));
        Check(!outOfOffice.Can(CrisisPath.ConveneCouncil));
        Check(outOfOffice.Desk.Start("file") == OfficeBlock.Authority && outOfOffice.InCrisis);
        var inquiry = Round();
        Check(inquiry.Desk.Start("inquiry") == OfficeBlock.None && inquiry.Sign(true, OldOrder.EffectiveAt));
        inquiry.AdvanceTo(OrderDay + Days(10));
        Check(inquiry.Desk.Transferred("inquiry") && !inquiry.Desk.IsCompletedCrownInquiry("inquiry"));
        Check(inquiry.Desk.WorkMinutes("inquiry") == Days(2) + 67);
    }

    private static void ReformWalkthrough()
    {
        static ReformView Play(params string[] commands) => WinterOffice.Reform(commands);
        static bool Offers(ReformView view, string id) => view.Choices.Any(c => c.Id == id);
        Check(Play().Choices.Length == 5 && Play().History.Length == 0);
        Check(Play("civil", "appoint").Detail.Contains("1 人在本城任职"));
        Check(Play("civil", "private").Detail.Contains("0 人在本城任职"));
        Check(Play("civil", "appoint", "next").Detail.Contains("2 人可投票"));
        Check(Play("civil", "private", "next").Detail.Contains("资格的有 0 人"));
        Check(!Offers(Play("crown", "military", "signature"), "withdraw"));
        Check(Offers(Play("crown", "review"), "withdraw"));
        Check(Play("crown", "review", "military", "withdraw").Detail.Contains("执行 1 次"));
        Check(Play("crown", "signature", "keep").Detail.Contains("交御前"));
        Check(Play("crown", "keep").Detail.Contains("交伊蕾娜"));
        Check(Offers(Play("speaker", "handover"), "council") && !Offers(Play("citizen", "handover"), "council"));
        Check(!Offers(Play("citizen", "handover"), "appeal") && Offers(Play("citizen", "prepare", "handover"), "appeal"));
        Check(Play("speaker", "handover", "council", "statement", "appeal", "remember", "testimony")
            .Detail.Contains("未收到原件"));
        Check(Play("citizen", "handover", "contact", "remember", "testimony", "later").Choices.Length == 0);
        Check(Play("citizen", "handover", "later").History.Length == 3);
        Throws<ArgumentException>(() => Play("citizen", "withdraw"));
        Throws<ArgumentException>(() => Play("citizen", "handover", "council"));
        Throws<ArgumentException>(() => Play("crown", "withdraw"));
        Throws<ArgumentException>(() => Play("speaker", "handover", "remember", "testimony"));
        Throws<ArgumentException>(() => Play("crown", "review", "review"));
    }

    private static void PoliticalActions()
    {
        var court = Round(rupture: false, caution: false);
        var desk = court.Desk;
        var reports = new OfficeDossier("oswin", [
            new("first", "财政呈件", "oswin", 1, 2, RecordSource.Receipt),
            new("second", "财政续呈", "oswin", 1, 2, RecordSource.OldRegister)
        ]);
        OfficeBlock Review(string paper) => desk.Compete(Executive.Emperor, OfficeAction.ImperialReview,
            Finance, "grant", court.Politics, court.Trust, reports, paper);
        Check(Review("first") == OfficeBlock.Authority && desk.PoliticalPoints == 30);
        Check(!court.Politics.BeginCaution(new(1031, 1, 1), true) &&
            court.Politics.BeginCaution(new(1035, 1, 1), true));
        Check(Review("first") == OfficeBlock.Prerequisite && desk.PoliticalPoints == 30);
        Check(reports.AtCourt("first", OrderDay, true) && reports.AtCourt("second", OrderDay, true));
        Check(desk.Request(OfficeAction.ImperialReview, "grant") == OfficeBlock.Incompatible);
        Check(desk.Compete(Executive.Princess, OfficeAction.ImperialReview, Finance, "grant", court.Politics,
            court.Trust, reports, "first") == OfficeBlock.Authority);
        Check(desk.Compete(Executive.Princess, OfficeAction.Mediate, Finance, "grant", court.Politics,
            court.Trust, court.Papers, "copy") == OfficeBlock.None);
        Check(desk.PoliticalPoints == 27 && desk.Dependence.Assignment("grant") == 3 && desk.AddedCrownPressure == 0);
        Check(court.Trust[Observer.Crown] == 29 && court.Trust[Observer.Ministries] == 52);
        Check(Review("first") == OfficeBlock.None && Review("first") == OfficeBlock.Prerequisite);
        Check(Review("second") == OfficeBlock.CoolingDown && desk.AddedCrownPressure == 2);
        Check(desk.Dependence.Assignment("grant") == 1 && desk.Dependence.Department(Finance) == 0);
        court.AdvanceTo(OrderDay + Days(3));
        Check(Review("second") == OfficeBlock.None && desk.PoliticalPoints == 19 && desk.AddedCrownPressure == 4);
        Check(desk.Dependence.Assignment("grant") == 0 && desk.ChairVacancies == 1 && desk.Vacancies(Finance) == 2);
    }
}
