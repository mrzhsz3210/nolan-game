using static Nolan.Core.Winter.Office.AdministrativeDesk;
using static Nolan.Core.Winter.Office.ChancellorTrialData;

namespace Nolan.Core.Winter.Office;

internal sealed partial class ElmConflictSession
{
    private long? _drafted, _signed, _demand, _seal, _takeover, _withdrawn;
    private bool _direct, _permit, _courtAccepted;
    private string _recipient = "";

    private void Orders()
    {
        switch (_stage)
        {
            case "court":
                Show("铎林市议会递件", "法院案通过。按听证时的承诺照单交卷。须先核对登记更正和赔偿申报的权限争议。", OrdinaryAt);
                Offer("file", "查阅铎林申请和法院受理回执", "transfer", () =>
                {
                    Advance(OrdinaryAt);
                    _courtAccepted = true;
                    _recipient = "帝国法院";
                });
                break;
            case "reply":
                Show("议会要求续查", "调卷决议已呈御前。档案官尚未收到正式文书。承认议会直接调取与特许本案移交，依据不同。", Start + 20);
                Offer("direct", "承认本次直接调卷，威望减五", "transfer", () => Handover(true));
                Offer("permit", "另签本案特许移交令", "transfer", () => Handover(false));
                Offer("seal", "起草封存令，暂不送达", "draft", () =>
                {
                    Advance(Start + 20);
                    _drafted = Now;
                });
                break;
            case "draft":
                Show("封存令尚未签署", "封存御前原令由皇帝独立决定。拟稿并未发生效力，签署后还须送到档案官手中。", Start + 60);
                Offer("sign", "奥斯温亲署封存令", "signed", () =>
                {
                    Advance(Start + 60);
                    _signed = Now;
                });
                break;
            case "signed":
                Show("两名送件人", "封存令已签。两份文书都在途中，国策仍照常推进。这道封存令不参加副署判定。", Start + 90);
                Offer("first", "核对档案官收到的第一份文书", "one", () => Deliver(_input.Reverse, Start + 90));
                break;
            case "one":
                Show("档案官只收了一件", (_seal == null ? "议会调卷决议" : "御前封存令") +
                    "已到。原件未动，另一份命令尚未送到。同时收到相抵命令时，危机将接管国策。", Start + 120);
                Offer("second", "核对第二份回执与原件所在", "direction", () => Deliver(!_input.Reverse, Start + 120));
                break;
        }
    }

    private void Handover(bool direct)
    {
        _direct = direct;
        _permit = !direct;
        if (direct) Require(_court.SpendPrestige(5));
        Advance(Start + 90);
        _demand = Now;
        _recipient = "中央议会";
    }

    private void Deliver(bool seal, long at)
    {
        Require(_signed.HasValue && _takeover == null && !(_input.CourtWin || _permit || _direct));
        Advance(at);
        if (seal) _seal = Now;
        else _demand = Now;
        if (_demand == null || _seal == null) return;
        _takeover = Math.Max(_demand.Value, _seal.Value);
        Require(_takeover == Now && _court.Politics.Break(DecreeSession.DateAt(Now), true, true));
        _court.Politics.Apply(_court.Desk, _court.Desk.Mandate, DecreeSession.DateAt(Now), false);
        BeginPhase(1);
    }
}
