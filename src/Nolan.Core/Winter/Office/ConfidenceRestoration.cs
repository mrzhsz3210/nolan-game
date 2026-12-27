using static Nolan.Core.Winter.Office.AdministrativeDesk;
using static Nolan.Core.Winter.Office.ChancellorTrialData;

namespace Nolan.Core.Winter.Office;

internal sealed partial class ConfidenceExperiment
{
    private void PromiseOptions()
    {
        Offer("remind", "查看送表承诺，走到届满前一日", "promise", () =>
        {
            _case.AdvanceTo(_case.Promise!.Due - Day);
            Require(_case.Reminder);
        });
    }

    private void Restoration()
    {
        switch (Page)
        {
            case "caretaker":
                Show("看守政府", FirstText + $"日常核款继续，新的内政方案暂停。伊蕾娜仍在职。改组只有一次，试耗两点。{At(_case.LastAt!.Value)} 再问的是「是否信任改组后的政府」。" + Balance);
                Offer("reform", "改按批次核查，保留财政大臣", "reform", () => Require(_case.Restructure(CoalitionChange.Policy)));
                Offer("replace", "布兰特交接，接任人等信任表决", "reform", () => Require(_case.Restructure(CoalitionChange.ReplaceFinance)));
                break;
            case "reform":
                Show("第二张表决纸", "「这次得把愿意留下我们的人，一个一个数清。」伊蕾娜说。可花三点向审计派保证表决后五日内提交去名核款表，换取一张保证票。违约扣四点议会信任。另可比较一席在表决前确实空缺的历史。");
                Offer("tie", "四十六人在任，不另作承诺", "last");
                Offer("promise", "花三点签下五日送表承诺", "last", () => Require(_case.PledgeReform()));
                Offer("vacancy", "核对第四十四席已经离任的档案", "last", () => Require(_case.RegisterVacancy()));
                break;
            case "last":
                int n = _case.Roster.IncumbentCount;
                Show("最后一次信任表决", $"现有 {n} 人在任，须 {n / 2 + 1} 票赞成政府留任。{(_case.Promise == null ? "没有另作承诺。" : "审计派有一张保证票，到会另计。")}第一次的不信任案已经封存。此番不足门槛，须依罢免条款办理。");
                Offer("final", "到期表决是否信任改组后的政府", "removal", () =>
                {
                    _case.AdvanceTo(_case.LastAt!.Value);
                    if (_case.Phase == ConfidencePhase.Restored) Go("restored");
                });
                break;
            case "restored":
                Show("恢复正常施政", FinalText + "看守限制解除，制度效果仍在。" +
                    (Office.BrandtInOffice ? "布兰特留任。" : "布兰特已经交接，接任手续生效。") +
                    $"余 {Office.Court.Desk.PoliticalPoints} 点。已付代价、法律、档案和承诺保留。" + Balance);
                if (_case.Promise != null) PromiseOptions();
                else Finish("close", "封存两次表决", "一席空缺", () =>
                    $"前次 {First.Votes.Length} 人在任，改组表决时剩 {Last.Votes.Length} 人。{Last.Yes} 票已足够。看守限制解除，不附带危机后遗症。" + Balance);
                break;
            case "promise":
                Show("核款表还差一张", $"明天 {At(_case.Promise!.Due)} 前须向{_case.Promise.Recipient}送达去名核款表。已经投出的票不会改变。逾期记违约，议会信任扣四点。");
                Finish("send", "按时提交获准的去名核款表", "收讫", () =>
                {
                    Require(_case.KeepPromise(true));
                    return $"承诺履行，回执入卷。议会信任 {_case.HouseTrust}。交涉花费已经付清，先前的人事决定原样保留。" + Balance;
                });
                Finish("late", "届满仍未交表", "错过期限", () =>
                {
                    _case.AdvanceTo(_case.Promise!.Due);
                    return $"期限届满，失约已经记下。议会信任降至 {_case.HouseTrust}。政治代价来自这份承诺，原表决结果仍然有效。" + Balance;
                });
                break;
            case "removal":
                Show("未能恢复信任", FinalText + "无御前决胜票。看守限制继续。伊蕾娜仍是宰相。御前坚持留任将进入宪政僵局，只有正式罢免生效才锁定失权。");
                Offer("insist", "奥斯温坚持政府留任", "deadlock", () => Require(_case.Retain()));
                Offer("propose", "依法提出罢免", "proposed", () => Require(_case.Propose()));
                break;
            case "deadlock":
                Show("宪政僵局", "「陛下的意思是，让我们明早仍来这里办公。」伊蕾娜按住了门。「明早能办的，只有今日没停的那几件。」不能用威望恢复信任，也不能重投或再次改组。此处只看两篇的危机入口。");
                Finish("emperor", "奥斯温篇，调取两份议事录", "危机国策树", () =>
                {
                    Require(_case.OpenCrisisFile(Executive.Emperor));
                    return $"议事录送达御前。两次表决的赞成数为 {First.Yes} 与 {Last.Yes}，各自的问题不同。皇帝仍坚持留任，威望原值 {Office.Court.Prestige}，看守限制继续。";
                });
                Finish("princess", "伊蕾娜篇，核对必要政务", "危机行政树", () =>
                {
                    Require(_case.OpenCrisisFile(Executive.Princess));
                    return "已付八千洛朗与暂缓清册都在。各部照旧核日常账，新的内政方案不能启动。没有发生正式罢免。僵局的其他出路留待后续剧情。";
                });
                break;
            case "proposed":
                bool report = Office.Post!.Terms.Removal == RemovalClause.Report;
                Show("查阅生效条款", report
                    ? "本份宪法要求呈告议会、说明理由并交接。少一道手续，罢免令都不能生效。"
                    : "御前已提出罢免。此版本还须中央议会另行正式确认。没有取得信任的那张表决纸不能充当确认书。");
                if (report)
                    Offer("report", "向议会说明并完成交接手续", "approved", () => Require(_case.VerifyRemoval(false, true, true)));
                else
                    Offer("confirm", "议会另行确认罢免", "approved", () => Require(_case.VerifyRemoval(true, false, false)));
                Finish("omit", "缺少必要手续，尝试签令", "手续未完", () =>
                {
                    Require(!_case.VerifyRemoval(false, true, false) && !_case.Order());
                    return "罢免尚未生效，原宰相仍在看守。已用的改组机会没有恢复，也未锁定失权。";
                });
                break;
            case "approved":
                Show("手续已齐", "原任宰相不用为自己的去留副署。试案约定御前签令后两日生效。届时才交出职权。");
                Offer("order", "签发罢免令，查看生效前一分钟", "ordered", () =>
                {
                    Require(_case.Order());
                    _case.AdvanceTo(Office.Post!.DismissalAt!.Value - 1);
                });
                break;
            case "ordered":
                Show("最后一分钟", $"现在是 {At(Office.Minute)}。罢免令于 {At(Office.Post!.DismissalAt!.Value)} 生效。伊蕾娜仍在任，尚未锁定失权。");
                Offer("effect", "推进一分钟，依法解职", "lost", () =>
                {
                    _case.AdvanceTo(Office.Post!.DismissalAt!.Value);
                    Require(Office.Court.BadEndingLocked && Office.Court.Papers.ReturnOriginal("register"));
                });
                break;
            case "lost":
                Show("失权已经锁定", $"罢免于 {At(Office.Court.LostAt!.Value)} 生效。交回原件，看守状态解除，帝国仍设宰相。伊蕾娜进入失权危机树。善后改变她能留下的证言，不能挽回结局。" + Balance);
                Finish("council", "以洛维恩议长身份召集市议会", "另一张议事桌", () =>
                {
                    Require(Office.Court.Take(CrisisPath.ConveneCouncil) && Office.Court.Take(CrisisPath.CityStatement));
                    return "洛维恩的城市代表陈述了交接经过。市议会仍可以收录她的意见。中央旧职与已锁定的个人结局均未改变。";
                });
                Finish("witness", "联系旧同僚，凭记忆作证", "退还原件以后", () =>
                {
                    Require(Office.Court.Take(CrisisPath.ContactColleague) && Office.Court.Take(CrisisPath.ReconstructFile)
                        && Office.Court.Take(CrisisPath.SendTestimony));
                    return "证言写的是她亲眼见过的那页，原件已经归还。旧同僚代为转交，失权结局保留。";
                });
                break;
            default: throw new InvalidOperationException(Page);
        }
    }
}
