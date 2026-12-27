using static Nolan.Core.Winter.Office.AdministrativeDesk;
using static Nolan.Core.Winter.Office.ChancellorTrialData;

namespace Nolan.Core.Winter.Office;

public static partial class WinterOffice
{
    public static ReformView Confidence(params string[] actions) => new ConfidenceExperiment().Play(actions);
}

internal sealed partial class ConfidenceExperiment : OfficeExperiment
{
    private ConfidenceCrisis _case = null!;
    private OfficeRoll First => _case.Negative!;
    private OfficeRoll Last => _case.Positive!;
    protected override string Title => "白榆 · 谁签的暂缓令";
    protected override string Preamble => "十二月一日，财政大臣赫德维希·布兰特反对暂缓两百户的冬赈。十日后，复核卷到了中央议会。「大臣，您当时说了什么？」她把纸转了半圈。「先请您读读右下角的签名。」";
    protected override void Begin()
    {
        SignHold();
        _case = new(Office);
    }

    private void Motion(Scrutiny subject) => Require(_case.Open(subject, DisputeTrigger.Compulsory));
    private void FileStake()
    {
        var bill = new MinistryBill(Office, BillKind.Treasury);
        Require(bill.FileNeeds(true) && bill.Prepare(true) && bill.Submit(Filing.Government));
        Require(bill.Agenda.Open() && bill.Schedule());
        Require(_case.Open(Scrutiny.Government, DisputeTrigger.Stake, bill: bill));
    }

    private string Balance => _case.AtStake == null ? "" :
        _case.AtStake.Effective ? "续拨授权已经生效，保留原案。" : "续拨案没有通过。";
    private string FirstText => First.Result + $"门槛 {First.Threshold} 票。";
    private string FinalText => Last.Result + $"门槛 {Last.Threshold} 票。";

    protected override void Describe()
    {
        switch (Page)
        {
            case "cases":
                Show(Office.Role, $"{At(Office.Minute)}。{(Office.Order!.Transferred ? "暂缓经御前署发。" : "暂缓令上有伊蕾娜的签名。")}财政部反对意见随卷送达，合法指令已执行。质询、追究渎职、表决是否信任大臣是三件事。现行制度允许议会走到哪一步？");
                Finish("reply", "质询、调查，要求公开答复", "两行不同的字", () =>
                {
                    Motion(Scrutiny.Answer);
                    return "「我说的是先付。」布兰特指着记录。「我领到的令，是暂缓。」议会收到财政部的答复。八千洛朗旧款照旧，是否有渎职另查。没有人因此自动离任。";
                });
                if (_case.Permitted(Scrutiny.Censure))
                    Finish("censure", "正式谴责，建议免职", "一份建议", () =>
                    {
                        Motion(Scrutiny.Censure);
                        return "议长将建议送交有权任免者。「先别收走我的公文匣。」布兰特说。议会可以谴责，也可以建议免职。没有免职决定，她仍须办公。";
                    });
                if (_case.Permitted(Scrutiny.Minister))
                    Offer("minister", "提出不信任财政大臣动议", "negotiation", () => Motion(Scrutiny.Minister));
                if (_case.Permitted(Scrutiny.Government))
                    Offer("government", "议会质问整届政府", "government");
                break;
            case "government":
                Show("谁愿替这笔钱担保", "「是我叫她等的。」伊蕾娜站了起来。可主动将续拨与政府存续相连。先表决法案，另表决不信任政府。后者通过便进入看守，最后仍未获信任须办罢免。普通预算受挫本身不启动倒阁。");
                Offer("motion", "按既有确认条款，议会提不信任案", "negotiation", () => Motion(Scrutiny.Government));
                Offer("stake", "主动押上政府存续，先议续拨案", "stake", FileStake);
                Offer("report", "另一历史，罢免只须呈告与交接", "negotiation", () =>
                {
                    Office = new(GoverningBasis.Cabinet, true);
                    Begin();
                    Motion(Scrutiny.Government);
                });
                Finish("reshape", "议会只要求改组", "尚未开票", () =>
                {
                    Motion(Scrutiny.Reshuffle);
                    return "议会要求内阁调整人事。政府未被表决为失去信任，仍可施政。看守政府的一次改组机会也未开始。";
                });
                break;
            case "stake":
                Show("先付还是先核", "续拨两千洛朗的议案已列入常会。留下政府是一张票，给不给钱又是一张票。前者以全体在任议员的过半数为准。这里先看续拨案的议事录。");
                Offer("pass", "续拨案二十四票通过，照常签署", "negotiation", () => Require(_case.DecideBill(true)));
                Offer("fail", "续拨案平票，皇帝决胜票反对", "negotiation", () => Require(_case.DecideBill(false)));
                break;
            case "negotiation":
                var target = _case.Motion == Scrutiny.Minister ? "财政大臣" : "整届政府";
                Show($"不信任{target}？", $"动议已收。试给三十日，{At(_case.FirstAt!.Value)} 表决。四十六人在任须二十四票。十二人公开赞成，九人公开反对，其余待定。保证与到场另记。皇帝没有决胜票。");
                Offer("explain", "亲自说明暂缓经过", "roll", () => Require(_case.Negotiate(Defense.Explanation)));
                Offer("disclose", "依法公布摘要，另看十六人缺席样本", "roll", () =>
                    Require(_case.Negotiate(Defense.PublishExtract, true) && _case.AttendanceSample(true)));
                Offer("court", "请御前出面或找独立议员", "bargaining");
                Offer("wait", "不再交涉，按原记录开会", "roll");
                break;
            case "bargaining":
                Show("先把条件写下来", "御前可以公开担保，也可要求先公布依法批准的摘要。独立议员另开一条，花三点交涉，表决后五日内提交去名核款表，换他保证反对动议。逾期扣四点议会信任。");
                Offer("endorse", "奥斯温公开担保", "roll", () => Require(_case.Negotiate(Defense.SeekCrown, answer: CourtPosition.Endorse)));
                Offer("conditional", "公开获准的摘要，取得有条件支持", "roll", () =>
                    Require(_case.Negotiate(Defense.SeekCrown, answer: CourtPosition.Conditional) && _case.Negotiate(Defense.PublishExtract, true)));
                Offer("decline", "御前拒绝担保", "roll", () => Require(_case.Negotiate(Defense.SeekCrown)));
                Offer("promise", "花三点，签下五日送表的承诺", "roll", () => Require(_case.Negotiate(Defense.Bargain)));
                break;
            case "roll":
                string defense = _case.Promise != null ? "独立议员保证投反对票，尚须到场。" :
                    _case.CrownReply switch
                    {
                        CourtPosition.Endorse or CourtPosition.Conditional => "御前已经公开支持，不能事后改票。",
                        CourtPosition.Decline => "御前没有出面，议员依自己的判断投票。",
                        _ => _case.Taken.Count > 0 ? "公开答复只影响事前态度，议员仍须自己投票。" : "未取得额外保证。"
                    };
                Show("点名以前", defense + $"议会信任 {_case.HouseTrust}。{At(_case.FirstAt!.Value)} 截止交涉。缺席与弃权不会减少在任人数。");
                Offer("vote", "到期逐席点名，表决不信任案", "division", () =>
                {
                    _case.AdvanceTo(_case.FirstAt!.Value);
                    if (_case.Phase == ConfidencePhase.Caretaker) Go("caretaker");
                });
                break;
            case "division" when _case.Phase == ConfidencePhase.MinisterGone:
                Show("当场免职", FirstText + $"财政大臣在 {At(Office.LeftAt!.Value)} 免职。议长合上簿子。「只写了她一个人的名字。」没有御前复决，宰相仍在任。");
                Finish("handover", "按现行人事程序交接", "原卷不撤", () =>
                {
                    Require(Office.FillFinance(true, true, true, true));
                    return $"职业文官依程序接任。布兰特的在任效果消失，新的加核需 {Office.AuditDays} 天。已付 {Office.Paid.Delivered} 洛朗、有效合同与调查卷均保留。议会没有替案件定罪。";
                });
                break;
            case "division":
                Show("不信任案未过", FirstText + "没有御前决胜票。大臣、宰相和政府仍在职。" + Balance);
                if (_case.Promise == null)
                    Finish("close", "封存议事录", "仍旧执政", () => FirstText + "不信任案失败。原票封存，任职未变。" + Balance);
                else PromiseOptions();
                break;
            default: Restoration(); break;
        }
    }
}
