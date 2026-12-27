using static Nolan.Core.Winter.Office.Ministry;
using static Nolan.Core.Winter.Office.AdministrativeDesk;

namespace Nolan.Core.Winter.Office;

public static partial class WinterOffice
{
    // 这些日期与身份只在独立对照中使用，不写入白榆冬赈主历或其他篇章。
    private const string Port = "wittingen";
    private static readonly DateOnly PortDay = new(1028, 3, 1);
    private static readonly long CourtDay = DecreeSession.At(new(1035, 11, 23)) + 9 * 60;
    private static readonly long Handover = CourtDay + 2 * Day;
    private static readonly long OrderDue = CourtDay + 10 * Day;

    private static CivilService PortExam()
    {
        var service = new CivilService(PortDay, [
            new("worker", Port, PortDay.AddYears(-8), null, true, true),
            new("student", Port, PortDay.AddYears(2), PortDay.AddYears(3), false, true)
        ]);
        service.Enact(new("experience", PortDay, true), ReformBasis.EnactedByFocus);
        service.ExtendFranchise(PortDay.AddYears(4), true);
        service.Examine("worker", Port, true);
        return service;
    }

    private static CivilRoll PollPort(CivilService service, bool hire)
    {
        if (hire) service.Appoint("worker", Port, true, new(PortDay.AddDays(15), PortDay.AddMonths(1), false));
        service.AdvanceTo(PortDay.AddMonths(2));
        return service.RegisterElection(Port)!;
    }

    private static DecreeSession TrialCourt(bool locked, bool speaker = true)
    {
        var desk = new AdministrativeDesk([
            new("joint", 4 * Day, [], [], Cost: 1) { Project = "winter" },
            new("check", 6 * Day, [Ministry.Finance], [], Cost: 2) { Project = "winter" }
        ], 20, minute: CourtDay);
        desk.SetAuthority(true, formalBreak: true);
        desk.Dependence.Open("winter", Ministry.Finance);
        for (int i = 1; i <= 4; i++)
            desk.Dependence.Record($"chair-{i}", 94, Ministry.Finance, true, project: "winter");
        desk.Dependence.MonthEnd(94);
        desk.Start("joint");
        desk.Start("check");
        var cabinet = new Cabinet([
            new(Agenda.Relief, Proposal.AidFirst, Relief, 10 * Day),
            new(Agenda.PreserveRoll, Proposal.PreserveRecords, Ministry.Finance, 4 * Day, Confirm: true) { Project = "winter" }
        ], []);
        cabinet.AdvanceTo(CourtDay);
        cabinet.Convene(Sitting.Council, true);
        cabinet.Adopt(Proposal.AidFirst, true, true, true);
        cabinet.Adopt(Proposal.PreserveRecords, true, true, true);
        var politics = new OfficePolitics();
        politics.IntroduceTension(new(1032, 11, 1), true);
        politics.BeginCaution(new(1033, 2, 1), true);
        politics.Break(new(1035, 8, 1), true, true);
        var papers = new OfficeDossier("irena", [
            new("register", "冬赈原册", "irena", CourtDay, CourtDay, RecordSource.CityList),
            new("stores", "军需供给册", "irena", CourtDay, CourtDay, RecordSource.Treasury, Military: true),
            new("notice", "冬赈到款回单", "irena", CourtDay, CourtDay, RecordSource.Receipt)
        ]);
        papers.Receive("register", CourtDay, desk.Mandate);
        return new(desk, cabinet, papers, politics, new OfficeTrust(crown: 29),
            new(speaker, false, true, true), prestige: 75, locked ? new(CourtDay, Handover) : null);
    }

    private static bool ReviewAtCourt(DecreeSession trial)
    {
        var reports = new OfficeDossier("oswin", [
            new("fiscal", "专项分摊呈件", "oswin", CourtDay, CourtDay, RecordSource.Treasury)
        ]);
        reports.AtCourt("fiscal", CourtDay, true);
        return trial.Desk.Compete(Executive.Emperor, OfficeAction.ImperialReview, Ministry.Finance, "winter",
            trial.Politics, trial.Trust, reports, "fiscal") == OfficeBlock.None;
    }

    private static string[] ReformComparisons()
    {
        static string Can(bool condition) => condition ? "可以" : "不能";
        var applicants = PortExam();
        var officers = PortExam();
        var noJob = PollPort(applicants, false);
        var inOffice = PollPort(officers, true);
        officers.AdvanceTo(inOffice.NextElection);
        var next = officers.RegisterElection(Port)!;

        var capacity = new AdministrativeDesk([], 100, appropriation: 2500);
        int first = capacity.TotalSlots;
        capacity.EstablishWorks();
        int tenth = capacity.TotalSlots;
        capacity.Expand(Ministry.Finance, true);
        int added = capacity.TotalSlots;
        foreach (var department in Enum.GetValues<Ministry>())
            while (capacity.Expand(department, true)) { }
        int full = capacity.TotalSlots;

        var joint = new AdministrativeDesk([
            new("survey", 12 * Day, [Works], []), new("budget", 19 * Day, [Ministry.Finance], []),
            new("conference", 2 * Day, [], ["survey", "budget"])
        ], 10);
        joint.EstablishWorks();
        joint.SetAuthority(true);
        joint.Start("survey");
        joint.Start("budget");
        joint.AdvanceTo(12 * Day);
        bool tooEarly = joint.Inspect("conference") == OfficeBlock.None;
        joint.AdvanceTo(19 * Day);
        bool ready = joint.Inspect("conference") == OfficeBlock.None;

        var trial = TrialCourt(false);
        bool before = trial.Inspect(true) == WithdrawalBlock.None;
        ReviewAtCourt(trial);
        bool after = trial.Inspect(true) == WithdrawalBlock.None;
        var limited = trial.Fork();
        limited.Limit(DecreeLimit.MilitaryRecords, true);
        bool military = limited.Papers.Receive("stores", limited.Minute, limited.Desk.Mandate);
        bool fiscal = limited.Papers.Receive("notice", limited.Minute, limited.Desk.Mandate);
        bool wasSigned = trial.Sign(true, Handover);
        trial.AdvanceTo(Handover);
        bool pending = trial.Cabinet.Item(Agenda.PreserveRoll) is { Transferred: true, State: OrderState.AwaitingSignature };
        int executed = trial.AdvanceTo(OrderDue).Length;
        int repeated = trial.AdvanceTo(OrderDue + Day).Length;

        var speaker = TrialCourt(true);
        var outside = TrialCourt(true, false);
        speaker.AdvanceTo(Handover);
        outside.AdvanceTo(Handover);
        outside.Papers.ReturnOriginal("register");
        var office = new Inspectorate();
        office.Establish(true, true);
        office.Promulgate(InspectionAct.Independent, true, 3 * Day);
        bool old = office.MayInspect(Subject.Municipality);
        office.AdvanceTo(3 * Day);
        bool current = office.MayInspect(Subject.Municipality);
        bool privateBooks = office.MayDemand(Subject.PublicContract, AccessScope.PrivateOperations);

        return
        [
            $"合格者有几张选票？\n维廷根两名居民中，一名货栈工人通过考试。留在货栈，本次官员互选可参加的有 {noJob.Electors.Length} 人。依法到岗后有 {inOffice.Electors.Length} 人。四年后扩权施行，{next.Electors.Length} 人有选票，其中仍只有 {next.Officials.Length} 人在任，未预分党派席位。",
            $"财政部再添一槽\n开局九部共 {first} 槽。成立工务部后共 {tenth} 槽，再给财政部扩编一槽，合计 {added} 槽。其他各部也扩到上限后共 {full} 槽。此时财政部{Can(capacity.Expand(Ministry.Finance, true))}继续扩编，申请未获受理就不扣费。",
            $"复测已完，能会商了吗？\n工务部用 {joint.CompletedAt("survey") / Day} 日交回桥址复测，释放自己的槽位。此时{Can(tooEarly)}召集出资会商。改为等到第 {joint.CompletedAt("budget") / Day} 日财政部核完分摊，{Can(ready)}会商。两部成果不再重复计时，会议也不等于开工许可。",
            $"谁接得下出资谈判？\n财政部照常自行核账，冬赈专项却连续由公主协调。奥斯温此时{Can(before)}收权。他亲阅分摊呈件后{Can(after)}另发撤令，额外承担 {trial.Desk.AddedCrownPressure} 点压力。达到条件时，是否签字仍由他决定。",
            $"只收回军需调阅权\n新敕只改军需卷宗。公主{Can(military)}再调军需供给册，{Can(fiscal)}取得冬赈到款回单，{Can(limited.Desk.Chair)}主持会议。次要国策槽{Can(limited.SecondFocusEnabled)}继续推进，财政部仍是原案承办机关。",
            $"同一天，已签与待签\n奥斯温{(wasSigned ? "另颁新敕" : "暂缓颁敕")}，两日后生效。冬赈指令此前已经签发，到第十日执行 {executed} 次，再过一日新增 {repeated} 次。另一份封存底册的拟稿{(pending ? "交御前待签" : "仍由原主持人待签")}，原有批复不作废。",
            $"撤令后谁能召集市议会？\n同一份撤令按前篇日期生效。仍任洛维恩市议会议长的伊蕾娜{Can(speaker.Can(CrisisPath.ConveneCouncil))}召集会议。失去议长职务时{Can(outside.Can(CrisisPath.ConveneCouncil))}沿用旧职。已交还冬赈原册，仍{Can(outside.Can(CrisisPath.ReconstructFile))}凭所知写下经过。",
            $"监察法还有三日施行\n监察机关已有建制。换用独立监察试案，法律颁行当日{Can(old)}调查一般市政，三日后施行才{Can(current)}。接受公共合同的商号须提供履约资料，监察员{Can(privateBooks)}借机索取无关的私人经营账册。"
        ];
    }
}
