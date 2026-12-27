using static Nolan.Core.Winter.Office.AdministrativeDesk;
using static Nolan.Core.Winter.Office.ChancellorTrialData;

namespace Nolan.Core.Winter.Office;

public static partial class WinterOffice
{
    private sealed partial class ChancellorTrial
    {
        private void OpenDocument(bool joint = false, bool low = false, bool personal = false)
        {
            _personal = personal;
            _file = ReadyDocument(joint, low ? 36 : 0, 1999, _post, !personal);
            if (personal)
            {
                _archive = new(_file);
                _file = _archive.TakePen()!;
                Require(_file.Present());
            }
            if (!_file.NeedsSignature) _page = "funds";
        }

        private void FileHistory(string record)
        {
            var old = ReadyDocument(office: _post);
            if (record == "signed") old.AdvanceTo(old.CompletedAt + 30L * Day);
            if (old.NeedsSignature)
            {
                if (record == "forced")
                {
                    old = ResponseSample(old, false);
                    Require(old.Impose());
                }
                else Require(old.SystemReview(ResponseMode.Automatic));
            }
            Require(old.Approve(true, true));
            old.AdvanceTo(Math.Max(old.Minute, old.LegalDate) + 10L * Day);
            _archive = new(old, record == "effect");
            _file = old;
        }

        private void Approvals(bool basis, bool funds, bool cash)
        {
            if (cash) Require(_file.ReceiveCash(1));
            Require(_file.Approve(basis, funds));
            _file.AdvanceTo(Math.Max(_file.Minute, _file.LegalDate));
        }

        private string FileSummary()
        {
            string effect = _file.EligibilityChanged ? "按原案由中央终审。" : "只施行改案，白榆保有终审权。";
            string promise = _file.BrokenPromise switch
            {
                true => "违背向白榆作出的承诺。", false => "保住了先前的承诺。", _ => "先前没有终审权承诺。"
            };
            string method = _file.Stamps[^1].Result switch
            {
                Disposition.Imposed => "拒签和强行颁行均留档。",
                Disposition.NotRequired => "按有限职权条款免副署。",
                _ => "已副署。"
            };
            return method + effect + promise + $"威望余 {_file.Prestige}，已转 {_file.Relief.Transferred} 洛朗，应付 {_file.Payable}。相位保留。";
        }

        private bool Document()
        {
            switch (_page)
            {
                case "origin":
                    bool requires = _post.NeedsSignature(Instrument.ReliefReview);
                    if (requires)
                    {
                        Offer("auto", "奥斯温篇 · 默认全部通过", "funds", () =>
                        {
                            OpenDocument();
                            Require(_file.SystemReview(ResponseMode.Automatic));
                        });
                        Offer("risk", "奥斯温篇 · 可能拒签", "pressure");
                        Offer("personal", "伊蕾娜篇 · 前篇只定方向", "personal", () => OpenDocument(personal: true));
                        Offer("history", "伊蕾娜篇 · 查阅前篇原件", "history");
                    }
                    else Offer("ordinary", "按有限职权条款继续办理", "funds", () => OpenDocument());
                    Show("1035 年 · 冬赈复核令", "财政部主张由中央终审缓征申请。" +
                        (_post.PromiseAt != null ? "奥斯温争取白榆一票时，曾书面保证由当地终审。" : "没有向白榆作过终审权承诺。") +
                        (requires ? "这份命令须副署。两档只改变系统代办方式，伊蕾娜本人处理时仍可选择。" : "按生效条款，此命令无须副署。"));
                    break;
                case "pressure":
                    Offer("ordinary", "财政部能自行核账", "draw", () => OpenDocument());
                    Offer("joint", "三城协议依赖伊蕾娜协调", "draw", () => OpenDocument(joint: true));
                    Offer("low", "先前另耗 36 威望，余 39", "draw", () => OpenDocument(low: true));
                    Show("不同的御前处境", "本次只改变一项条件。强行颁行试耗 40 威望。若三城出资协议仍靠伊蕾娜，绕过副署以后还要找到能实际接手的人。");
                    break;
                case "draw":
                    Offer("a", "读回判定前，取样甲", "funds", () => _file = ResponseSample(_file, true));
                    Offer("b", "读回判定前，取样乙", "object", () => _file = ResponseSample(_file, false));
                    Show("一次有争议的副署", "首要国策已完成，原次槽带着 20／40 日工作量升位。财政部和白榆意见不一。伊蕾娜可能提出异议。两份固定样本分别保存一次判定，查看报告不会重抽。");
                    break;
                case "personal":
                    Offer("sign", "亲自副署当前文本", "funds", () => Require(_file.Decide(true)));
                    if (_file.Text == ReliefText.CentralRuling)
                        Offer("revise", "请财政部改为只提复核意见", "amendText", () => Require(_file.RequestRevision()));
                    if (!_file.RequestedAt.HasValue || !_file.MeetingAt.HasValue || !_file.ExplainedAt.HasValue)
                        Offer("inquire", "补件、召开会议或向议会说明", "inquire");
                    Offer("refuse", "正式拒绝当前文本", "handoff", () => Require(_file.Decide(false)));
                    Show("伊蕾娜 · 待签的冬赈令",
                        (_file.Text == ReliefText.CentralRuling ? "当前文本交中央终审。" : "改案只许财政部提出意见，最后由白榆决定。") +
                        (_file.ReceivedAt != null ? "补件已收。" : "") + (_file.MeetingAt != null ? "各部意见已附卷。" : "") +
                        (_file.ExplainedAt != null ? $"议会听过说明，信任 {_file.Trust[Observer.House]}。" : "") +
                        "这里由本人作答。暂缓与拒签分开记录。");
                    break;
                case "inquire":
                    if (!_file.RequestedAt.HasValue)
                        Offer("papers", "暂缓，要求补齐原卷", "wait", () => Require(_file.RequestEvidence()));
                    if (!_file.MeetingAt.HasValue)
                        Offer("meet", "召开中央政务会议", "personal", () => Require(_file.Convene()));
                    if (!_file.ExplainedAt.HasValue)
                        Offer("explain", "向中央议会说明异议", "personal", () => Require(_file.Explain()));
                    Show("还有哪些办法", "会议可收集各部意见。公开说明后，议会会据所知评判此事。谁都没有代替伊蕾娜签字。");
                    break;
                case "wait":
                    Offer("receive", "一日后核实补件", "personal", () =>
                    {
                        _file.AdvanceTo(_file.Minute + Day);
                        Require(_file.ReceiveEvidence(true));
                    });
                    Show("待补材料", "前件保留。等待期间没有正式拒签记录，不能据此强行颁行。国策槽继续运作。");
                    break;
                case "amendText":
                    Offer("accept", "协商一致，换用保留地方终审的文本", _personal ? "personal" : "funds", () =>
                    {
                        Require(_file.Revise(true));
                        if (!_personal) Require(_file.SystemReview(ResponseMode.Automatic));
                    });
                    Show("修订复核办法", "财政部只提意见，白榆保有终审权。原版不生效。改案还要重新取得副署，并核对法定授权和原拨款。");
                    break;
                case "handoff":
                    Offer("forward", "封存拒签，转到御前核对皇帝的选项", "object");
                    Conclude("return", "留在伊蕾娜篇，保留异议", () =>
                        "拒签已送御前。伊蕾娜不能代奥斯温花费威望。复核令尚未施行，相位保留。");
                    Show("伊蕾娜 · 拒签已入卷", "当前文本未获副署。接下来由奥斯温处理。本次对照可转到另一篇的同一份文件，保留已经作出的拒签决定。");
                    break;
                case "consent":
                    Offer("agree", "亲自同意协商后的原案", "funds", () => Require(_file.Negotiate(true)));
                    Conclude("decline", "维持拒签", () => "御前未取得副署。保留拒签原件，威望没有支出。");
                    Show("伊蕾娜 · 接受新一轮协商吗", "皇帝愿意再谈原案，仍须伊蕾娜本人同意。既有拒绝继续留档。");
                    break;
                case "object":
                    if (_file.Text == ReliefText.CentralRuling) Offer("revise", "修改原案，保留白榆终审", "amendText");
                    if (_personal) Offer("talk", "再邀协商，交还伊蕾娜本人决定", "consent");
                    else Offer("talk", "花一天协商，谈妥原案", "funds", () => Require(_file.Negotiate()));
                    if (_file.CanForce)
                        Offer("force", "由奥斯温耗 40 威望强行颁行", "funds", () =>
                        {
                            Require(_file.Impose());
                            if (_file.NeedsConference) _page = "coordinate";
                        });
                    Conclude("hold", "暂置公文，观察二十日", () =>
                    {
                        Require(_file.Shelve());
                        _file.AdvanceTo(_file.Minute + 20L * Day);
                        return $"新首项已完成 {_file.SecondaryDays}／40 日。复核令仍待处理，未开启中央终审权，原国策没有重做。伊蕾娜仍任宰相。";
                    });
                    Show("奥斯温 · 收到拒签", (_file.Text == ReliefText.CentralRuling ? "伊蕾娜对中央终审提出异议。" : "修改后仍有异议。") +
                        $"御前信任 {_file.Trust[Observer.Crown]}。国策已经完成，次项现有 {_file.SecondaryDays}／40 日。威望余 {_file.Prestige}。" +
                        (_file.CanForce ? "强行颁行不取代其他法定手续。" : "余额不足 40，不能强行颁行。"));
                    break;
                case "coordinate":
                    Offer("retain", "仍请伊蕾娜协调，另用一天", "funds", () => Require(_file.Coordinate(false)));
                    Offer("replace", "另召三城出资方，三天后交接", "funds", () => Require(_file.Coordinate(true)));
                    Show("三城还在等谁", "皇帝绕过了副署，三城出资协议仍由伊蕾娜维系。若另有人确实接手，降低这件专项的依赖。财政部日常核账不受牵连。");
                    break;
                case "funds":
                    Offer("all", "授权与拨款齐备，现金充足", "issued", () => Approvals(true, true, true));
                    Offer("law", "已有拨款，缺法定授权", "missing", () => Approvals(false, true, true));
                    Offer("budget", "已有授权，缺拨款", "missing", () => Approvals(true, false, true));
                    Offer("short", "批足两千，实有 1,999 洛朗", "issued", () => Approvals(true, true, false));
                    Show("另外两道手续", (_file.Stamps[^1].Result switch
                    {
                        Disposition.Imposed => $"拒签后强行颁行，威望余 {_file.Prestige}。",
                        Disposition.NotRequired => "有限职权案无须副署。", _ => "已副署。"
                    }) + (_file.ReassignedAt != null ? "三城协议已交新人办理。" : "") +
                        "最早 12 月 4 日施行。请对照同一复核令在不同授权和拨款记录下的办理结果。");
                    break;
                case "missing":
                    Offer("complete", "再过一日，依法补齐手续", "issued", () =>
                    {
                        _file.AdvanceTo(_file.Minute + Day);
                        Require(_file.Approve(true, true));
                    });
                    Conclude("stop", "留待补议", () => "手续未取得，复核令未施行，指令还未开始倒计时。已办国策仍然完成，未转款。");
                    Show("施行日已到", (_file.BudgetAt == null ? "还缺拨款批复。" : "还缺法定授权。") +
                        "原国策保留完成记录。依赖新法的办法暂不能用，十日指令尚未发出。");
                    break;
                case "issued":
                    Offer("execute", "到指令届满，核对实付", "paid", () =>
                    {
                        _file.AdvanceTo(_file.DueAt!.Value);
                        if (_file.Payable > 0) _page = "balance";
                    });
                    Show("命令已生效", $"实际施行于{When(_file.EffectiveAt!.Value)}。十日指令在{When(_file.DueAt!.Value)}到期。原国策已结清，市库还没收款。");
                    break;
                case "balance":
                    Offer("topup", "次日补足一洛朗", "paid", () =>
                    {
                        _file.AdvanceTo(_file.Minute + Day);
                        Require(_file.ReceiveCash(1));
                    });
                    Conclude("due", "保留应付", FileSummary);
                    Show("一洛朗欠款", FileSummary());
                    break;
                case "paid":
                    Conclude("close", "查阅原令与市库回单", FileSummary);
                    Show("冬赈款到账", FileSummary());
                    break;
                case "history":
                    Offer("signed", "月底已有自愿副署", "inherited", () => FileHistory("signed"));
                    Offer("forced", "正式拒签后强行颁行", "inherited", () => FileHistory("forced"));
                    Offer("effect", "只保留某日施行的经过", "inherited", () => FileHistory("effect"));
                    Show("查前篇留下的档案", "在伊蕾娜篇从月初重看。本次只能补足原件的空白，不改变已经确定的签字、署名、费用或日期。");
                    break;
                case "inherited":
                    void Note(string id, string label, DetailOfFile note) =>
                        Offer(id, label, "inspect", () => Require(_archive.Supplement(note)));
                    if (_archive.Read().Stamps.Any(s => s.Result == Disposition.Refused))
                    {
                        Note("reason", "写明异议理由", DetailOfFile.ExplainRefusal);
                        Note("evidence", "留存拒签证据", DetailOfFile.FileEvidence);
                    }
                    else
                    {
                        Note("balance", "核对冬赈账册", DetailOfFile.CheckBalance);
                        if (_file.Tenure.PromiseAt.HasValue)
                            Note("city", "核对白榆承诺书", DetailOfFile.ConsultCity);
                    }
                    Show("伊蕾娜 · 十二月初", _archive.Read().Stamps.Length == 0
                        ? "当前还没有可见的署名。仅补充核账和相容的协商经过，既有日期不变。"
                        : "原件已记下拒签和强行颁行。可以留下异议与证据，不能改成自愿副署，也不会再扣一次威望。");
                    break;
                case "inspect":
                    Conclude("later", "按记录日期查看施行与付款", () =>
                    {
                        _archive.AdvanceTo(_file.Minute);
                        var known = _archive.Read();
                        string source = known.Stamps.Length switch
                        {
                            0 => "档案只确认施行事实，未补造副署。",
                            1 => $"原签字仍在{When(known.Stamps[0].At)}。", _ => "拒签、强行颁行同时保留。"
                        };
                        return $"{source}沿用既有威望支出 {known.PrestigeCharged}，市库共收 {known.Paid} 洛朗。新补的经过没有重复支付。";
                    });
                    Show("已补足一段经过", "补记封入本篇。到先前发生的施行与付款日期查阅原记录，所有事项只结算一次。");
                    break;
                default: return false;
            }
            return true;
        }
    }
}
