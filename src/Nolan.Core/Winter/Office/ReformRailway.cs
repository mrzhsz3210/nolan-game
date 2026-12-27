using static Nolan.Core.Winter.Office.ChancellorTrialData;

namespace Nolan.Core.Winter.Office;

public static partial class WinterOffice
{
    private sealed partial class ReformWorkshop
    {
        private BridgeConference? _bridge;

        private string Railway()
        {
            if (_bridge == null)
            {
                Add("start", "召集会商，等两部交来结果", () =>
                {
                    _bridge = new();
                    _bridge.AdvanceTo(BridgeConference.CompletionAt);
                    return _bridge.Waiting;
                });
                return "1033 年 11 月 1 日。前篇只定下中央与地方合资。艾森格拉特的矿石若要经朗根塔尔运到铎林，得先把谷桥的钱凑出来。财政部核中央份额，工务部复查桥址。两部都交卷后，由伊蕾娜主持联席会。";
            }
            var conference = _bridge;
            if (conference.Waiting)
            {
                Add("finance", "请财政部把三份预算并排列出", () => conference.Answer(Executive.Princess, "finance"));
                Add("cities", "先请三城各自确认愿付的数目", () => conference.Answer(Executive.Princess, "cities"));
                return "11 月 22 日九时，联席会谈办到一半。三城代表都说，邻城肯出这笔钱。伊蕾娜拿起铅笔，在三张预算纸中间画了一座桥。「哪位肯告诉我，它的另一头落在哪儿？」";
            }
            if (conference.Completed(BridgeConference.Topic) == null)
            {
                Add("resume", "从原进度继续主持，收取回件", () =>
                {
                    conference.AdvanceTo(BridgeConference.CompletionAt);
                    return conference.Completed(BridgeConference.Topic).HasValue;
                });
                string selected = conference.Decision == "finance" ? "先把三份预算并排核对。" : "先取各城愿意负担的数目。";
                return $"{selected}联席会已办一日，尚余一日。原主持槽仍占用，政治点数余 {conference.RemainingPoints}。这次答复已经记下。分摊协议、各城同意和拨款仍待办理。";
            }
            if (conference.Report == null)
            {
                Add("present", "把已选的核查结果附卷呈请御前", conference.Present);
                return conference.Decision == "finance"
                    ? "财政部并列表上，谷桥在三页里都写作「由邻城负担」。会谈已结束，主持槽释放。向御前呈件时，附上已收到的这份并列表。"
                    : "三张回函合起来够四成。代表们愿意谈的数目，还须各自回城办理预算。会谈已结束，主持槽释放。向御前呈件时，附上三城意向书。";
            }

            bool Record(bool agreement, bool consent, int amount)
            {
                Require(conference.RegisterShares([
                    new("艾森格拉特", 15, true, true, 15),
                    new("朗根塔尔", 10, agreement, consent, agreement && consent ? 10 : 0),
                    new("铎林", 15, true, true, 15)
                ]));
                if (!conference.LocalAgreement)
                    return Finish((agreement ? "朗根塔尔尚未依法同意。" : "谷桥分摊协议尚未签齐。") +
                        "代表的意见不能代替地方手续。预算仍待决，中央没有署发拨款指令，工程没有开工。");
                Require(conference.Authorize(true));
                conference.AdvanceTo(conference.DueAt!.Value);
                Require(conference.Transfer(amount));
                return Finish(conference.ReadyForWorks
                    ? "三城协议、地方同意与预算批准均齐。指令签发两日后，中央实到六十万，地方实到四十万洛朗。财源已齐，移交工务部另核承建与施工条件。尚未动工。"
                    : $"三城实际到款四十万洛朗，中央获准六十万，指令到期只付 {conference.CentralPaid} 万。仍有一万欠付，工程暂不具备资金条件。");
            }

            Add("agree", "协议、同意、批准与款项齐备", () => Record(true, true, 60));
            Add("short", "各项同意已齐，中央少付一万", () => Record(true, true, 59));
            Add("refuse", "朗根塔尔未同意市库出资", () => Record(true, false, 0));
            Add("unsigned", "谷桥分摊协议未签齐", () => Record(false, false, 0));
            return $"御前收件，所附为《{conference.Report.Attachments.Single()}》。试案谷桥需一百万洛朗，中央六成，三城四成。先核各城协议与同意，再看中央批准和实款。";
        }
    }
}
