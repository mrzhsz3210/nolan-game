using static Nolan.Core.Winter.Office.AdministrativeDesk;
using static Nolan.Core.Winter.Office.ChancellorTrialData;

namespace Nolan.Core.Winter.Office;

public static partial class WinterOffice
{
    private sealed partial class ChancellorTrial
    {
        private bool Tenure()
        {
            switch (_page)
            {
                case "roles":
                    Offer("decree", "原有主持敕令仍有效", "old");
                    Offer("dismiss", "已有宰相，核对罢免条款", "versions");
                    Offer("succeed", "宰相准备继位", "thrones");
                    Offer("judge", "收到最高院长兼任提议", "judge", () => _post = Seated());
                    Show("交接试案", "四份假设经历都涉及白榆冬赈。先按旧敕或新法判断今天谁有权办理，再看失去职务或继承皇位时，伊蕾娜还握有哪些实际权力。");
                    break;
                case "old":
                    Conclude("keep", "保留主持敕令到退位前夕", () =>
                    {
                        var court = TrialCourt(false);
                        court.AdvanceTo(OrderDue);
                        Require(!court.BadEndingLocked && court.Desk.Chair);
                        return "兄妹在冬赈复核上仍有分歧。伊蕾娜继续主持中央政务会议。沿用旧制没有自动撤令，也没有触发失权。";
                    });
                    Conclude("limit", "只收回冬赈专项署发权", () =>
                    {
                        var court = TrialCourt(false);
                        Require(court.Limit(DecreeLimit.Signature, true, "winter") && !court.BadEndingLocked);
                        return "封存底册的拟稿改交御前署发。其余政务仍由伊蕾娜主持。部分限权没有关闭次槽，也没有锁定失权结局。";
                    });
                    Offer("withdraw", "继承一份已签、两日后生效的撤令", "withdraw",
                        () => _court = TrialCourt(true));
                    Show("没有设相", "1035 年十一月，伊蕾娜凭敕令在办冬赈。若完全撤令，须已有相应政治阶段、足够威望、低信任和低依赖。这里另备了一份在前篇已经满足条件并签字的历史。");
                    break;
                case "withdraw":
                    Offer("handover", "按时交还原册，进入危机树", "crisis", () =>
                    {
                        _court.AdvanceTo(Handover);
                        Require(_court.Papers.ReturnOriginal("register") && _court.BadEndingLocked);
                    });
                    Show("已签的撤令", "11 月 25 日九时交接。原件须退回，已经知道的事实保留。伊蕾娜不能靠本篇另算的依赖提前、推翻或改写撤令。");
                    break;
                case "seated":
                    Offer("file", "到次年办理冬赈命令", "origin");
                    Offer("remove", "核对这部宪法下的罢免程序", "remove");
                    Offer("throne", "按本次条款继位", "throne");
                    Offer("judge", "核对最高院长兼任资格", "judge");
                    Show("伊蕾娜已出任宰相", $"相位生效。{(_post.PromiseAt != null ? "还须履行向白榆作出的终审权承诺。" : "未许下终审权承诺。")}议会信任 {_post.Court.Trust[Observer.House]}。试案中旧敕随即交接，职权依新法取得。撤回旧授权不能废除相位。");
                    break;
                case "judge":
                    Conclude("office", "另获任命、确认并安排回避", () =>
                    {
                        Require(_post.AcceptChiefOffice(true, true, true) && !_post.CanSitInCase(true, true));
                        return "伊蕾娜可以办理院务。涉及自己终审权承诺的诉讼须回避，不能以最高院长身份替合议庭裁断。兼任不增加任何地方议席。";
                    });
                    Conclude("skip", "只凭宰相任命书要求兼任", () =>
                    {
                        Require(!_post.AcceptChiefOffice(false, false, false));
                        return "缺少独立任职资格和兼任确认，不能接掌院务。原有宰相职权照旧。";
                    });
                    Show("另一份任命书", "试案另查最高院长资格、议会确认与回避安排。担任宰相不会自动取得其他职务，院务和案件裁判分别核对。");
                    break;
                case "versions":
                    void Choice(string id, string label, RemovalClause removal, bool speaker = true) =>
                        Offer(id, label, "remove", () => _post = Seated(Usual with { Removal = removal }, speaker));
                    Choice("direct", "皇帝直接罢免", RemovalClause.Crown);
                    Choice("report", "须呈告、说明和交接", RemovalClause.Report);
                    Choice("confirm", "须中央议会确认", RemovalClause.Confirm);
                    Choice("former", "须议会确认，已卸任地方议长", RemovalClause.Confirm, false);
                    Show("选择已经生效的制度", "以下历史中的第一任宰相都是伊蕾娜。改变罢免程序或地方职务，比较她离任后可以采取的行动。");
                    break;
                case "remove":
                    Offer("propose", "由皇帝正式提出罢免", "formal", () => Require(_post.ProposeDismissal(true)));
                    Conclude("cancel", "不提罢免，只处理旧敕", () =>
                    {
                        Require(_post.Court.Desk.Mandate.ChangeDecree(false).StatutoryPost);
                        return "相位来自宪法。撤回旧敕不能解除在任宰相。伊蕾娜继续行使法定职权。";
                    });
                    Show("保留制度，更换任职者", "一次副署争议不会启动罢免。即使皇帝能直接更换宰相，仍须对现任者作出明确决定。");
                    break;
                case "formal":
                    if (_post.Terms.Removal == RemovalClause.Report)
                    {
                        Offer("report", "向议会说明并完成交接手续", "dismiss", () => Require(_post.Report(true, true)));
                        Conclude("omit", "尚未交接便要求生效", () =>
                        {
                            Require(!_post.Report(true, false) && !_post.OrderDismissal(_post.Minute));
                            return "交接手续不齐，罢免不生效。原任宰相仍有职权。";
                        });
                    }
                    else if (_post.Terms.Removal == RemovalClause.Confirm)
                    {
                        Offer("accept", "议会正式确认罢免", "dismiss", () => Require(_post.Confirm(true)));
                        Conclude("reject", "议会未予确认", () =>
                        {
                            Require(!_post.Confirm(false) && !_post.OrderDismissal(_post.Minute));
                            return "议会没有同意，罢免不能生效。相位及现任者均保留。";
                        });
                    }
                    else Offer("direct", "直接办理，无须议会确认", "dismiss");
                    Show("任免条款", "罢免提议已经送达。照本次修宪确定的办法办理。任免不需要宰相为自己的去留副署。");
                    break;
                case "dismiss":
                    Offer("order", "签发罢免令，两日后生效", "transition",
                        () => Require(_post.OrderDismissal(_post.Minute + 2L * Day)));
                    Show("罢免条件已具备", "提出、说明或议会同意仍须落实在罢免令上。解除职务的时间以生效时刻为准。");
                    break;
                case "transition":
                    Offer("handover", "依法交接，退回冬赈原册", "crisis", () =>
                    {
                        _post.AdvanceTo(_post.DismissalAt!.Value);
                        _court = _post.Court;
                        Require(_court.Papers.ReturnOriginal("register") && _court.BadEndingLocked);
                    });
                    Show("现任宰相仍在职", $"罢免将于{When(_post.DismissalAt!.Value)}生效。今天仍由伊蕾娜执政。");
                    break;
                case "crisis":
                    string loss = _court.LostBy == OfficeLoss.Dismissal ? "正式罢免已生效，帝国仍设宰相。" :
                        "主持敕令已撤回，旧授权终止。";
                    if (_court.Can(CrisisPath.ConveneCouncil))
                        Offer("council", "召集洛维恩市议会", "crisis", () => Require(_court.Take(CrisisPath.ConveneCouncil)));
                    if (_court.Can(CrisisPath.CityStatement))
                        Offer("statement", "请城市代表陈述交接经过", "crisis", () => Require(_court.Take(CrisisPath.CityStatement)));
                    if (_court.Can(CrisisPath.ContactColleague))
                        Offer("contact", "联络旧日同僚", "crisis", () => Require(_court.Take(CrisisPath.ContactColleague)));
                    if (_court.Can(CrisisPath.ReconstructFile))
                        Offer("remember", "凭记忆写下清册内容", "crisis", () => Require(_court.Take(CrisisPath.ReconstructFile)));
                    else if (_court.Can(CrisisPath.SendTestimony))
                        Offer("send", "托同僚转交证言", "crisis", () => Require(_court.Take(CrisisPath.SendTestimony)));
                    Conclude("close", "结束这次交接", () => loss + "失权结局已经锁定。即使以后取得别的身份，也不能把这次失权改成达成真正主线。");
                    Show("伊蕾娜 · 失权后的危机", loss + "失权结局已锁定，仍可选择交接后的行动。" +
                        (_court.Links.CouncilSpeaker ? "仍任地方议长。" : "已经卸任地方议长。") +
                        (_court.History.Contains(CrisisPath.SendTestimony) ? "议会收到证言，未收到原件。" : "已退回原册，无权凭旧职调卷。"));
                    break;
                case "thrones":
                    Offer("both", "宰相与皇位可以兼任", "throne", () => _post = Seated(Usual with { Succession = SuccessionClause.Both }));
                    Offer("leave", "继位当日卸任宰相", "throne", () => _post = Seated());
                    Offer("interim", "试行兼任三十日", "throne", () => _post = Seated(Usual with { Succession = SuccessionClause.Interim }));
                    Show("先看生效的兼任条款", "这三份历史中都没有发生政治罢免。新君依法掌权，另看继位当日如何交接宰相职务。");
                    break;
                case "throne":
                    string Accede()
                    {
                        Require(_post.Succeed(true, true));
                        string handover = _post.TransferAt.HasValue
                            ? "暂时兼任三十日，届满依约交出相位。"
                            : _post.Incumbent ? "继续兼任宰相。" : "同日卸任宰相。";
                        return "继位生效，操作至此结束。尾声里，伊蕾娜" + handover +
                            "她仍有实际执政权。此处不授予真正主线或共同终章。";
                    }
                    Conclude("govern", "按生效条款继位，接掌国玺", Accede);
                    Show("伊蕾娜即将继位", "按已经生效的制度交接。继位即进入尾声。过渡期限只用于交接记录。");
                    break;
                default: return false;
            }
            return true;
        }
    }
}
