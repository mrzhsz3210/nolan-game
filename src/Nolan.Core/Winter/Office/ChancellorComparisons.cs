using static Nolan.Core.Winter.Office.AdministrativeDesk;
using static Nolan.Core.Winter.Office.ChancellorTrialData;

namespace Nolan.Core.Winter.Office;

public static partial class WinterOffice
{
    private static string[] ChancellorComparisons()
    {
        var half = Ready();
        var pledge = half.Fork();
        Require(half.Negotiate(CityApproach.Consult, true) && half.DecideWhiteElm());
        Require(pledge.Negotiate(CityApproach.Promise, true) && pledge.DecideWhiteElm());
        var halted = Ready(suspended: true);
        var restored = halted.Fork();
        Require(restored.SetCity(4, true, false) && restored.Negotiate(CityApproach.Promise, true) && restored.DecideWhiteElm());
        halted.AdvanceTo(halted.Until!.Value);
        restored.AdvanceTo(restored.Until!.Value);
        var order = ReadyDocument();
        var alteration = order.Fork();
        Require(order.SystemReview(ResponseMode.Automatic) && order.Approve(true, true));
        Require(alteration.Decide(false) && alteration.Revise(true) && alteration.Decide(true) &&
                alteration.Approve(true, true));
        order.AdvanceTo(order.LegalDate);
        alteration.AdvanceTo(alteration.LegalDate);
        var disputed = ResponseSample(ReadyDocument(joint: true), false);
        decimal initial = disputed.SecondaryDays;
        disputed.AdvanceTo(disputed.Minute + 20L * Day);
        Require(disputed.Impose() && disputed.Approve(true, true));
        var independent = disputed.Fork();
        Require(disputed.Coordinate(false) && independent.Coordinate(true));
        disputed.AdvanceTo(disputed.DueAt!.Value);
        var copy = new DocumentInheritance(disputed);
        copy.AdvanceTo(disputed.Minute);
        Require(copy.Supplement(DetailOfFile.ExplainRefusal));
        var retained = copy.Read();
        var office = Seated();
        var refused = office.Fork();
        Require(office.ProposeDismissal(true) && office.Confirm(true) && office.OrderDismissal(office.Minute));
        Require(refused.ProposeDismissal(true) && !refused.Confirm(false) && !refused.OrderDismissal(refused.Minute));
        var accession = Seated();
        var another = Seated(Usual with { Succession = SuccessionClause.Both });
        var interim = Seated(Usual with { Succession = SuccessionClause.Interim });
        Require(accession.Succeed(true, true) && another.Succeed(true, true) && interim.Succeed(true, true));
        static string Promise(ChancellorDocument file) => file.BrokenPromise == true ? "违约" : "履约";
        static string InOffice(ChancellorTenure term) => term.Incumbent ? "继续在任" : "已经离任";
        return
        [
            $"白榆的最后一票\n十三城批准、六城否决。白榆从 48% 增至 {half.WhiteElmYes}%，仍只有 {half.Approvals} 城批准。若书面保证保留本市终审权，支持率达到 {pledge.WhiteElmYes}%。御前来电簿暂记 {pledge.KnownApprovals} 城，正式票已达 {pledge.Approvals} 城。",
            $"接管期间还能投票吗？\n七城停会到期，只有 {halted.Approvals} 城批准，设相路线{(halted.RouteClosed ? "永久关闭" : "保留")}。只让白榆恢复议事，行政接管不变。地方派系依承诺投票，期满共有 {restored.Approvals} 城批准，可继续办理签署。",
            $"同一张承诺书\n财政部要求中央终审，默认副署经过 {order.Rolls} 次拒签抽取，原案施行后{Promise(order)}。改成财政部只提意见，由白榆保有终审权。伊蕾娜副署第 {alteration.Edition} 版，施行后{Promise(alteration)}。两边的十日指令都要等到期才能转款。",
            $"公文待签，国策怎样走？\n冬赈首项办完，次项已积累 {initial} 日。拒签后再等二十天，有效工作量达到 {disputed.SecondaryDays} 日。若绕过本人，三城协议另找人接手比请她继续协调多用 {(independent.EffectiveAt - disputed.EffectiveAt) / Day} 日，财政部本身的依赖仍为 {independent.Dependence.Department(Ministry.Finance)}。",
            $"拒签原件换篇以后\n前篇拒签后强行颁行。伊蕾娜补录异议依据，原件仍有 {retained.Stamps.Length} 项记录，耗费威望共 {retained.PrestigeCharged}，市库实收 {retained.Paid} 洛朗。过账 {disputed.Transfers.Length} 次，没有再扣威望或补写自愿副署。",
            $"罢免改变了什么？\n两份修正案都要求议会确认罢免。议会拒绝，伊蕾娜{InOffice(refused)}。议会同意，罢免令生效后她{InOffice(office)}，转入失权危机树，帝国{(office.OfficeExists ? "仍设" : "已废")}宰相。",
            $"登基当天的相位\n按即位卸任条款，伊蕾娜{InOffice(accession)}。允许兼任时她作为宰相{InOffice(another)}。过渡案在尾声记下 {(interim.TransferAt - interim.Minute) / Day} 日后的交接。三案的新君均掌实权，操作都在继位时结束。"
        ];
    }
}
