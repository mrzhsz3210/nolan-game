using static Nolan.Core.Winter.Office.AdministrativeDesk;
using static Nolan.Core.Winter.Office.ChancellorTrialData;

namespace Nolan.Core.Winter.Office;

internal sealed partial class ElmConflictSession
{
    private int _phase;
    private long _phaseStart;
    private string _direction = "", _administrativeAction = "", _term = "";
    private string _city = "";
    private long? _cityDue;
    private bool _cityDelivered, _cityBroken, _familyConsent, _list, _recused, _settled;
    private bool _jointEscort;
    private long DayInPhase(int days) => _phaseStart + days * Day;
    private long Midpoint => DayInPhase(_phase is 1 or 4 ? 1 : 7);
    private long Deadline => DayInPhase(_phase switch
    {
        1 when _direction == "accord" && _term == "list" => 2,
        3 => 28,
        4 => 4,
        _ => 14
    });

    private void BeginPhase(int phase)
    {
        Require(phase == _phase + 1 && _takeover.HasValue && !_settled && !_runningSince.HasValue);
        _stage = "direction";
        _phase = phase;
        _direction = _term = "";
        _phaseStart = Now;
        if (phase == 2) _courtAccepted = true;
        if (phase == 3 && _input.Promised) _cityDue = DayInPhase(14);
    }

    private void Crisis()
    {
        switch (_stage)
        {
            case "direction": Direction(); break;
            case "terms": Terms(); break;
            case "task": Task(); break;
            case "final":
                Show("现场命令仍在", "现场尚未交火。必须撤回冲突命令。即使同意交卷，兄妹仍将进入权力争夺。没有退位书，不发生皇位交接。", Now + 30);
                Offer("remove", "御前撤回现场命令与封存令", "authority", () => EndStandOff(false));
                Offer("joint", "交换停令回执，安排共同护送", "authority", () => EndStandOff(true));
                break;
            case "authority":
                Show("核对行政权", "冲突命令已经撤回。交接按现行法定职权进行，明确的旧决定继续有效。", Now);
                if (Lost)
                    Offer("preserve", "保留证言和地方职务，确认交接", "transfer");
                else if (_court.Desk.Mandate.StatutoryPost)
                    Offer("statute", "按相位条款保留行政和副署权", "transfer");
                else
                {
                    Offer("report", "加强御前呈报，保留主持权", "transfer", () =>
                        Require(_court.Limit(DecreeLimit.Report, true)));
                    Offer("retain", "暂不另行限权", "transfer");
                }
                break;
        }
    }

    private void Direction()
    {
        void Choose(string id, string label) => Offer(id, label, "terms", () =>
        {
            Require(_direction.Length == 0 && _runningSince == null);
            _runningSince = Now;
            _direction = id;
            Advance(Midpoint);
        });
        switch (_phase)
        {
            case 1:
                Show("两令都到了", "档案官登记两令，原件未动。常规国策已冻结。可由伊蕾娜先办理一次职权范围内的事务，再由奥斯温选定交涉方向。", Midpoint);
                Choose("accord", "谈本次特许交卷");
                Choose("contest", "保留调度权，争议送交法院");
                AdministrativeChoice();
                break;
            case 2:
                Show("法院受理权限争议", "铎林递交申请。受理不决定裁判，先前的法院交卷条件须重新商定。" +
                    (_list ? "可沿用已核妥的清单。" : "须另核原令及行动回报清单。"), Midpoint);
                Choose("judicial", _list ? "按原清单重谈法院查验" : "重拟清单，商谈法院查验");
                Choose("reserve", "只谈保管，暂不允交");
                break;
            case 3:
                Show("各城分别答复", _input.Promised ?
                    "御前曾答应送白榆一份本城冬赈费用核对表。到期须履行，不能以往日的承诺再换一次支持。" :
                    "白榆要求核对本城冬赈费用。可议送表办法。各城声明不能代替中央表决。", Midpoint);
                Choose("consult", "先公开征求各城书面意见");
                if (!Lost || _administrativeAction == "local")
                    Choose("bargain", "请地方议长出面协调白榆条件");
                break;
            case 4:
                Show("最后四日", "城际交涉结束，现场尚未交火。选择推进方向后，若邀请家属参加新的政治行动，须再取得本人授权。", Midpoint);
                Choose("withdraw", "先约定撤回现场命令");
                Choose("stand", "维持对峙，等候最后交涉");
                break;
        }
    }

    private void AdministrativeChoice()
    {
        if (_administrativeAction.Length != 0) return;
        if (Lost)
        {
            if (_court.Can(CrisisPath.ConveneCouncil))
                Offer("local", "以洛维恩议长身份召集市议会", "direction", () =>
                {
                    Require(_court.Take(CrisisPath.ConveneCouncil));
                    _administrativeAction = "local";
                });
            return;
        }
        bool post = _court.Desk.Mandate.StatutoryPost;
        var id = post ? "cabinet" : "chair";
        Offer(id, post ? "由宰相召集各部协调保管手续" : "凭敕令主持中央政务会议", "direction", () =>
        {
            Require(_court.Cabinet.Convene(Sitting.Council, _court.Desk.Chair));
            _administrativeAction = id;
        });
    }

    private void Terms()
    {
        void Decide(string id, string label, Action? apply = null) => Offer(id, label, "task", () =>
        {
            _term = id;
            if (_phase == 3) _city = id;
            apply?.Invoke();
        });
        switch (_phase)
        {
            case 1:
                Show("移交条件", "是否核齐原令和行动回报？清单不能替代交接。与议会谈妥特许和清单，可尽早撤令。", _direction == "accord" ? DayInPhase(2) : Deadline);
                Decide("list", "核对两份原件，拟定护送清单", () => _list = true);
                Decide("guard", "先登记保管人，原件不动");
                break;
            case 2:
                Show("当事人回避", "伊蕾娜可交本人证言，不能参与法官合议。法院方案若谈妥，须另取查验回执并公布主要认定。", Deadline);
                Decide("recuse", "正式声明回避，不参与保管协商", () => _recused = true);
                Decide("keep", "只保留本人陈述，继续磋商");
                break;
            case 3:
                Show("白榆的核对表", (_direction == "bargain" ? "地方议长已协调查阅范围。" : "白榆回复只取本城核对表。") +
                    (_input.Promised ? "旧诺还余七日。送表不再收交涉费。" : "若作新承诺，七日内送达去名表。") +
                    "未按期送达，议会信任减二。", DayInPhase(14));
                if (_input.Promised)
                    Decide("honor", "按旧诺送达去名表", () => _cityDelivered = true);
                else
                    Decide("pledge", "耗两点，承诺七日内送表", () =>
                    {
                        ChargeCity("elm-table", 2);
                        _cityDue = Now + 7L * Day;
                    });
                Decide("decline", _input.Promised ? "本阶段不送表，到期记失约" : "不另作承诺");
                break;
            case 4:
                Show("家属的新用途", "听证时的陈情授权不能直接用于这次政治行动。是否另取授权，只影响家属能否参加联署。", Deadline);
                Decide("consent", "另取同意，准许本次联署", () => _familyConsent = true);
                Decide("private", "不参加联署，保留原委托");
                break;
        }
    }

    private void Task()
    {
        bool early = _phase == 1 && _direction == "accord" && _list ||
            _phase == 2 && _direction == "judicial" && _recused;
        string pending = _phase switch
        {
            1 when early => "双方已接受特许移交和清单。",
            1 => "暂未谈拢。铎林市议会将递交申请。",
            2 when early => "查验清单、保管和回避办法均已商定。",
            2 => "受理在先，原件仍未交付。等各城正式答复。",
            3 when _cityDelivered => "白榆已收表。原有付款和承诺各记一次。",
            3 when _cityDue.HasValue => "白榆尚未收表。跨过期限将记失约。",
            3 => "各城意见分别列册，不折算为中央票数。",
            _ => _familyConsent ? "另取得本次联署授权，家属名单不公开。" : "家属不参与新的政治行动。"
        };
        Show("接续既定任务", pending + (early || _phase == 4 ? "收束后将进入权力争夺，不能回到共同执政阶段。" :
            "本阶段须办完才可另选方向。"), _phase == 3 && _cityDue.HasValue && !_cityDelivered ? _cityDue : Deadline);
        if (_phase == 3 && _term == "pledge" && !_cityDelivered)
            Offer("deliver", "在期限前送达白榆，继续本阶段", "task", () =>
            {
                Advance(_cityDue!.Value - Day);
                _cityDelivered = true;
            });
        Offer("finish", early ? "办结本阶段，确认撤令和解" : _phase == 4 ?
            _direction == "withdraw" ? "按约撤回命令" : "走到交火前最后一次交涉" :
            _phase == 3 && _cityDue.HasValue && !_cityDelivered ? "届满未交，记失约并继续" : "办结本阶段，接收下一批公函",
            "direction", () =>
            {
                Advance(Deadline);
                if (_phase == 4 && _direction == "stand")
                {
                    _stage = "final";
                    return;
                }
                _runningSince = null;
                if (early || _phase == 4) Settle();
                else BeginPhase(_phase + 1);
            });
    }

    private void EndStandOff(bool joint)
    {
        Advance(Now + 30);
        _runningSince = null;
        _jointEscort = joint;
        Settle();
    }

    private void Settle()
    {
        Require(_takeover.HasValue && _withdrawn == null);
        _withdrawn = Now;
        _settled = true;
        _permit = _phase == 1;
        _recipient = _permit ? "中央议会" : "帝国法院";
        _list = true;
        _stage = "authority";
    }
}
