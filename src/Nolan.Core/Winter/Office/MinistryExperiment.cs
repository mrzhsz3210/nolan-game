using static Nolan.Core.Winter.Office.ChancellorTrialData;

namespace Nolan.Core.Winter.Office;

internal sealed partial class MinistryExperiment : OfficeExperiment
{
    private ContractPilot _pilot = null!;
    private MinistryBill _bill = null!;
    private MinistryAgenda Calendar => _bill.Agenda;
    protected override string Title => "白榆 · 一张退回的呈文";
    protected override string Preamble => "1035 年冬，白榆递来一份招工雇约。离厂要搬家，最后一栏却没填日期。「他们今晚就能叫我走？」伊蕾娜把纸翻过来，背面写着冬赈领粮的地址。先选她今天的职权。";
    private string Powers => Office.Basis switch
    {
        GoverningBasis.Decree => "可安排核查、先后与跨部协调。草案送御前提出。大臣由公主推荐，皇帝决定。",
        GoverningBasis.Limited => "可独立改进列明的行政流程。法案经御前。可正式推荐大臣，皇帝仍能自行任免。",
        GoverningBasis.Executive => "可制订全国行政规范，直接提一般法案。指定改革先请旨。大臣由宰相提名、皇帝批准。",
        _ => "主导内政，普通法案、重大改革均可以政府名义提出。组阁须维持议会信任，再由皇帝任命。"
    };

    protected override void Describe()
    {
        switch (Page)
        {
            case "cases":
                Show(Office.Role, Powers + "现有授权不能自行追加拨款、改法、接管城市、下军令或代审案件。");
                Offer("pilot", "把搬离期限写进两城雇约", "pilot");
                Offer("agenda", "争取本月的冬赈议程", "agenda", () => Draft(BillKind.Treasury, true, true));
                Offer("bill", "从各部需求编到生效", "bill");
                Offer("staff", "把财政大臣的异议附卷", "staff");
                break;
            case "pilot":
                Show("两城都来要了副本", "「您只批给我一行字也成。」铎林来人用指甲在空白处划了一下。「得填个搬出去的日子，叫人能赶回去收拾。」维廷根也想在公办招工雇约里试行。先查御前原件。");
                Offer("local", "御前拒拨全国推广款，准许自费", "local", () =>
                    _pilot = new(Office, TrialAuthority.NationalFundingRejected));
                Offer("earlier", "补录两城试办，奥斯温篇已封存", "local", () =>
                {
                    _pilot = new(Office, TrialAuthority.NationalFundingRejected);
                    _pilot.InheritDecision();
                });
                Finish("ban", "明令禁止，换部门改题重报", "公文上的两行标题", () =>
                {
                    var ban = new ContractPilot(Office, TrialAuthority.LocalBan);
                    Require(!ban.TryLocal(PilotTown.Dorlin, true, true, 80, true));
                    return "「你们划掉的是标题。」书记员把禁令铺在新封皮旁。「雇约里，一字没改。」两城不得试办，市库仍未支出。";
                });
                break;
            case "local":
                Show("市库给了回信", "两城在自己权限内订公办雇约。铎林核得八十洛朗，维廷根六十。当地同意和实款缺一不可。地方事项可分别办理，中央已驳回的推广款不得重报。");
                Offer("both", "两城分别同意并自费履约", "unlock", () =>
                {
                    Require(_pilot.TryLocal(PilotTown.Dorlin, true, true, 80, true));
                    Require(_pilot.TryLocal(PilotTown.Wittingen, true, true, 60, true) && _pilot.Unlocked);
                });
                Finish("short", "维廷根只到账五十九洛朗", "少一枚硬币", () =>
                {
                    Require(_pilot.TryLocal(PilotTown.Dorlin, true, true, 80, true));
                    Require(!_pilot.TryLocal(PilotTown.Wittingen, true, true, 59, true));
                    return "铎林支了八十洛朗，搬离日照约填写。维廷根差一洛朗，尚不能开办。两城试点只成了一处，全国推广国策还未解锁。";
                });
                Finish("failed", "两城都付款，维廷根未履约", "钉在门上的告示", () =>
                {
                    Require(_pilot.TryLocal(PilotTown.Dorlin, true, true, 80, true));
                    Require(_pilot.TryLocal(PilotTown.Wittingen, true, true, 60, false));
                    return "铎林的雇约生效。维廷根花了六十洛朗，搬离通告仍在当夜送到，复核只追这座城。两城未都办成，推广国策仍未解锁。";
                });
                Finish("grant", "再报原来那笔中央款", "驳回原案", () =>
                {
                    Require(!_pilot.TryLocal(PilotTown.Dorlin, true, true, 80, true, true));
                    return "原拨款已经由御前否决。呈件退回，市库没有收到这笔款。中央决定没有追溯取消其他合法地方措施。";
                });
                break;
            case "unlock":
                Show("两个搬离日", "「我写得太大，末一个字歪了。」铎林的工头寄来了填好的样本。两城支出共一百四十洛朗。推广国策已开放，暂占零槽。无强制倒计时，也不切换国策树。");
                Finish("keep", "保留两城雇约，暂不推广", "留在两城的条款", () =>
                    $"两城的雇约继续有效，全国法没有变化。推广国策占 {_pilot.OccupiedSlots} 槽。奥斯温以后何时答复，不影响这两份雇约。");
                if (_pilot.EarlierChapterClosed)
                    Finish("inherit", "在伊蕾娜篇核对前篇记录", "原来的签名栏", () =>
                    {
                        Require(!_pilot.Start(Executive.Emperor, true));
                        return "前篇未启动推广。新补的试办记录解释了哪两座城先有雇约，不能替奥斯温补点国策。";
                    });
                else
                    Finish("start", "切到奥斯温玩家，自主启动国策", "一份新草案", () =>
                    {
                        Require(_pilot.Start(Executive.Emperor, true));
                        return $"奥斯温将推广研究排入空槽，现占 {_pilot.OccupiedSlots} 槽。研究刚开始。两城履约，全国立法尚未办理。";
                    });
                break;
            case "staff":
                Show("布兰特没有收回意见", "「八百户领过了，另外两百户等不得。」财政大臣把笔搁下。「您要暂缓余款，请把这句话也记进去。」伊蕾娜看着她。「连同我的名字。」试案只暂缓争议款，十日复核。");
                Offer("order", Office.Basis == GoverningBasis.Limited ? "核查照办，暂缓令转御前署发" : "签发暂缓令，附财政大臣异议", "order", SignHold);
                break;
            case "order":
                Show("第十日的复核卷", $"签发后按期完成，未再抽取服从结果。财政部的异议和调查卷均在。布兰特在任时，本案加核试需 {Office.AuditDays} 天。八千洛朗已付，另两千仍待处理。");
                Offer("leave", "按既定人事事件接受辞呈", "appointment", () => Require(Office.ResignByEvent()));
                Finish("retain", "留任并继续核查", "保留署名", () =>
                    $"布兰特仍可到会说明，加核需 {Office.AuditDays} 天。对经办人的调查另走程序，暂缓令和质询均不能证明渎职。");
                break;
            case "appointment":
                Show("一把空椅子", $"布兰特已离职，加核改需 {Office.AuditDays} 天。{Powers}这里只办理既定职业文官的接任手续。");
                Finish("appoint", Office.Personnel switch
                {
                    AppointmentRoute.Organize => "内阁提出人选，获信任后御前任命",
                    AppointmentRoute.Nominate => "宰相提名并副署，御前批准",
                    _ => "按职权推荐，由御前决定任命"
                }, "接任人签了收条", () =>
                {
                    Require(Office.FillFinance(true, true, true, true));
                    return $"新任大臣接过原卷。已付 {Office.Paid.Delivered} 洛朗、有效雇约与调查记录都在。私人署名留在卷上，布兰特的在任效果已结束。";
                });
                Finish("alone", "由皇帝单独任命", "任命书的效力", () => Office.FillFinance(false, true, false, false)
                    ? "御前有权自行任命。新任接卷，无须党派分配。已付八千洛朗、调查和有效雇约保留。"
                    : "缺少现行制度要求的提名或组阁手续，单凭御前任命未能接任。离职仍然有效。");
                break;
            default: Legislation(); break;
        }
    }
}
