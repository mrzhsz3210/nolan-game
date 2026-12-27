using Nolan.Core.Rules;
using static Nolan.Core.Winter.Office.AdministrativeDesk;
using static Nolan.Core.Winter.Office.ChancellorTrialData;

namespace Nolan.Core.Winter.Office;

internal sealed partial class ElmConflictSession
{
    private long? _transferred, _investigated, _published;
    private bool _proposed;
    private OfficeRoll? _law, _appropriation;
    private int _paid;

    private long NextMeeting()
    {
        var today = DecreeSession.DateAt(Now);
        return DecreeSession.At(new DateOnly(today.Year, today.Month, 1).AddMonths(1)) + 9 * 60;
    }

    private static OfficeRoll Count()
    {
        var roll = OfficeRoll.Winter(HouseQuestion.Ordinary, House, backing: true);
        Require(roll.Decision == CentralDecision.Passed);
        return roll;
    }

    private string Disposition => _paid > 0 ? $"家属实际领取 {_paid} 洛朗。" :
        _appropriation == null ? "补偿法已通过，拨款待议。" : "已有拨款，尚未签领。";

    private void Transfer()
    {
        switch (_stage)
        {
            case "transfer":
                Show("核对移交清单", $"指定收件方为{_recipient}。档案官仍持原件。交接不授权家属使用未公开文字。", Now + Day);
                Offer("transfer", $"依清单交付{_recipient}", "study", () =>
                {
                    Require(_recipient.Length > 0 && (_seal == null || _withdrawn.HasValue));
                    Advance(Now + Day);
                    _transferred = Now;
                });
                break;
            case "study":
                var review = _recipient == "帝国法院";
                Show(review ? "等候合议" : "等待调查报告", $"原件已交{_recipient}。尚无认定，公众只能查到移交消息。", Now + 7 * Day);
                Offer("investigate", review ? "查收法官合议裁判" : "查收议会调查报告", "public", () =>
                {
                    Advance(Now + 7 * Day);
                    _investigated = Now;
                });
                break;
            case "public":
                Show("依法披露的范围", "核查已经结束。主要认定、未公开的御前原令与家属可以引用的内容分别登记。", Now + Day);
                Offer("publish", "依法公布主要认定，隐去具名附件", "propose", () =>
                {
                    Advance(Now + Day);
                    _published = Now;
                });
                if (_recipient == "中央议会")
                    Offer("limit", "仅公布办结消息，限制阅卷", "propose", () => Advance(Now + Day));
                break;
            case "propose":
                Show("给家属的赔偿案", "调查办结。受理申报与实际赔款须另办手续。先拟赔偿法案和配套拨款请求。", Now + Day);
                Offer("propose", "御前另提赔偿法案及拨款请求", "bill", () =>
                {
                    Advance(Now + Day);
                    _proposed = true;
                });
                break;
            case "bill":
                Show("常会议程", "本次常会有五点。普通赔偿法案占一点，另审追加拨款需两点。城市声明不折成中央席位。", NextMeeting());
                Offer("vote", "查收议会表决和签署记录", "budget", () =>
                {
                    Require(_proposed);
                    Advance(NextMeeting());
                    _law = Count();
                });
                break;
            case "budget":
                Show("法案已签，拨款待议", _law!.Result +
                    $"本次议程余四点。赔偿法案已获签署，追加拨款 {Compensation} 洛朗尚未表决。", Now + Day);
                Offer("budget", "提审追加案，通过后另行签准", "receipt", () =>
                {
                    Advance(Now + Day);
                    _appropriation = Count();
                });
                Offer("defer", "本次暂不提审追加案", "closed");
                break;
            case "receipt":
                Show("待家属签领", _appropriation!.Result + $"追加 {Compensation} 洛朗已获签准，常会议程余两点。款项尚在国库。", Now + 3 * Day);
                Offer("claim", "核验具名申报，按有效凭证支付", "closed", () =>
                {
                    Advance(Now + 3 * Day);
                    Require(_law != null && _appropriation != null && _paid == 0 &&
                        _funds.Apply(new RuleBatch { Costs = [new("cash", Compensation)] }).Success);
                    _paid = Compensation;
                });
                Offer("wait", "签领材料待补，留款在库", "closed");
                break;
            case "closed":
                Show(_takeover == null ? "移交与赔偿" : "权力争夺仍在继续", Disposition +
                    (_takeover == null ? Lost ? "既往失权记录保留。" : "未发生两令冲突，兄妹尚可共事。" :
                    "交卷争议解决，兄妹决裂，原来的发展阶段已经结束。未交火，皇位另依法交接。"), null);
                break;
            default: throw new InvalidOperationException("无效的交卷阶段。");
        }
    }
}
