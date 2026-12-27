using static Nolan.Core.Winter.Office.AdministrativeDesk;

namespace Nolan.Core.Winter.Office;

internal sealed partial class ElmConflictSession
{
    private string Authority => Lost ? "中央失权已锁定。保留洛维恩市议会议长职务。" :
        _court.Desk.Mandate.StatutoryPost ? "实权宰相。依在任条款主持、署发和副署。" :
        _court.Desk.Mandate.ImperialReports ? "主持敕令部分限权。加强御前呈报，仍可主持。" :
        "主持敕令有效。可协调各部，无权自行调取封存原令。";

    private string Outcome => _settled ? "撤令和解。兄妹决裂，转入权力争夺。" :
        _takeover != null ? "两令均已送到，原件未动。兄妹已决裂。" :
        _signed.HasValue ? "封存令已签，尚未发生两令冲突。" :
        _direct ? "本案承认议会直接调卷。未设一般调卷权。" :
        _permit ? "御前特许本案。一般调卷权仍有争议。" :
        _input.CourtWin ? "法院方案通过，适用会前交卷承诺。" : "议会续查通过，御前尚未正式答复。";

    private IEnumerable<string> Papers()
    {
        yield return _input.CourtWin ? "陈情意见已计票 · 法院方案" : "陈情意见已计票 · 议会续查";
        if (_seal.HasValue && (_demand == null || _seal < _demand))
            yield return $"{Stamp(_seal.Value)}  封存令签收";
        if (_demand.HasValue) yield return $"{Stamp(_demand.Value)}  调卷决议签收";
        if (_seal > _demand) yield return $"{Stamp(_seal!.Value)}  封存令签收";
        if (_takeover.HasValue) yield return $"{Stamp(_takeover.Value)}  两令到齐登记";
        if (_courtAccepted) yield return "法院受理回执 · 权限争议";
        if (_list || _input.CourtWin) yield return "交卷清单 · 仅列件名";
        if (_recused) yield return "伊蕾娜声明回避 · 另存本人证词";
        if (_input.Promised || _city == "pledge") yield return "白榆阅表约定 · " +
            (_cityDelivered ? "已送达" : _cityBroken ? "逾期未交" : _cityDue != null ? $"限 {Stamp(_cityDue.Value)}" : "待核");
        if (_familyConsent) yield return "家属另行授权 · 仅限本次联署";
        if (_withdrawn.HasValue) yield return $"{Stamp(_withdrawn.Value)}  撤令回执";
        if (_jointEscort) yield return "联合护送 · 双方回执已交换";
        if (_transferred.HasValue) yield return $"{Stamp(_transferred.Value)}  {_recipient}收讫原件";
        if (_investigated.HasValue) yield return _recipient == "帝国法院" ? "法院合议裁判已作出" : "议会续查已办结";
        if (_published.HasValue) yield return $"{Stamp(_published.Value)}  公布主要认定，原件未公开";
        if (_proposed) yield return "赔偿法案和配套拨款请求已收件";
        if (_law != null) yield return "赔偿法案 · " + _law.Result;
        if (_appropriation != null) yield return "拨款决议 · " + _appropriation.Result;
        if (_paid > 0) yield return $"赔款收讫 · {_paid} 洛朗";
    }

    private string[] Positions() =>
    [
        "御前 · " + (_withdrawn != null ? "冲突命令已撤" : _seal != null ? "要求维持封存" :
            _input.CourtWin ? "照约移交法院" : _direct ? "确认直接移交" : _permit ? "本案特许" : "尚无送达回执"),
        "议会 · " + (_input.CourtWin ? "交法院办理" : _withdrawn != null ? "接受移交办法" : "要求直接续查"),
        "法院 · " + (_recipient == "帝国法院" && _investigated != null ? "合议裁判已作出" :
            _courtAccepted ? _transferred != null ? "收卷待合议" : "已受理，待查验" : "尚无受理记录"),
        "中央行政 · " + (_administrativeAction is "chair" or "cabinet" ? "各部已会商" :
            Lost ? "御前承接主持公务" : "必要政务照常办理"),
        "地方 · " + (_phase >= 3 ? "各城已分别答复" : _administrativeAction == "local" ? "洛维恩市议会已召集" : "未收各城正式答复"),
        "公众 · " + (_published != null ? "仅主要认定已公开" : "未取得认定与原件")
    ];

    private ElmConflictView Read()
    {
        bool active = _takeover != null && !_settled;
        long workThrough = _takeover ?? Now;
        decimal first = (workThrough - StartedBefore) / (decimal)Day;
        decimal second = Lost ? 5m : first / 2;
        decimal railway = 10 + (Now - Start) / (decimal)Day;
        var duty = _routine.State(Agenda.Routine);
        var roll = _ordinary?.Rolls ?? 0;
        bool objection = _ordinary?.Stage == DocumentStep.Objection;
        string countersign = _ordinary == null ? "复核令按旧制，无须宰相副署" :
            _ordinary.Stamps.IsEmpty ? "复核令待副署" : objection ? "复核令另案拒签，尚未颁行" : "复核令已副署，另验预算";
        string status = duty == OrderState.Completed ? "已办结" : duty == OrderState.InForce ? "在办" : "待签";
        return new()
        {
            Stage = _stage, Phase = _phase, Title = _title, Detail = _detail, Clock = Stamp(Now),
            Minute = Now, NextMinute = _next, NextDate = _next is long n ? Stamp(n) : "本案已结",
            Authority = Authority, Outcome = Outcome, Direction = _direction, CityAction = _city,
            History = [.. _history], Choices = [.. _options.Select(pair => new ReformChoice(pair.Key, pair.Value.Label))],
            Positions = Positions(), Documents = [.. Papers()],
            Slots =
            [
                $"原首槽 · {first:0.###} 日，{(_takeover == null ? "在办" : "冻结")}",
                $"原次槽 · {second:0.###} 日，{(Lost ? "撤令停用" : _takeover == null ? "半速" : "冻结")}",
                $"危机槽 · {(_settled ? "转权力争夺" : !active ? "未开" : _runningSince == null ? "待选方向" : "一项在办")}",
                $"日耗累计 · 原槽 {_normalFees:0.00}，临时槽 {_emergencyFees:0.00} 点"
            ],
            Accounts =
            [
                $"中央现款 {Money("cash")}，已付薪俸 {Money("payroll")} 洛朗",
                $"铁路 {railway:0.##} / 180 日，期间已付 {Money("rail")} 洛朗",
                $"日常产出 {Money("production")} 件，例行收报{status}",
                countersign + (roll == 0 ? "。" : "。已判定一次。"),
                $"政治点 {Money("politics"):0.##}，交涉已耗 {_cityCosts}，威望 {_court.Prestige}",
                $"赔偿拨款 {(_appropriation == null ? 0 : Compensation)}，家属实领 {_paid} 洛朗"
            ],
            Promised = _input.Promised, CityDueAt = _cityDue, CityDelivered = _cityDelivered, CityBroken = _cityBroken,
            FamilyConsent = _familyConsent, CourtAccepted = _courtAccepted, Transferred = _transferred != null,
            PublicFindings = _published.HasValue, Settled = _settled, Ruptured = _court.Politics.Rupture != null,
            LostPower = Lost, Partial = _court.Desk.Mandate.ImperialReports,
            Direct = _direct, SpecialPermit = _permit, Drafted = _drafted.HasValue, Signed = _signed.HasValue,
            Investigated = _investigated != null, Proposed = _proposed, BillPassed = _law != null,
            Budgeted = _appropriation != null, Paid = _paid, PowerStruggle = _settled,
            DraftAt = _drafted, SignedAt = _signed, DemandAt = _demand, SealAt = _seal, TakeoverAt = _takeover,
            WithdrawalAt = _withdrawn, TransferredAt = _transferred, RulingAt = _recipient == "帝国法院" ? _investigated : null,
            FindingsAt = _published, AdministrativeAction = _administrativeAction, Recipient = _recipient,
            CanChair = _court.Desk.Chair, CanIssue = _court.Desk.Mandate.CanSign(null), MustCountersign = _ordinary != null,
            OrdinaryRolls = roll, Objected = objection, Routine = duty, Prestige = _court.Prestige,
            ActiveSlots = _takeover == null ? Secondary ? 2 : 1 : _runningSince == null ? 0 : 1,
            CrisisSlots = active ? 1 : 0, PrimaryDays = first, SecondaryDays = second,
            CrisisDays = _crisisWork / (decimal)Day, OriginalCosts = _normalFees, CrisisCosts = _emergencyFees,
            CityCosts = _cityCosts, Points = Money("politics"), RailwayDays = railway,
            RailwayPaid = Money("rail"), Salaries = Money("payroll"), Production = Money("production"), Cash = Money("cash")
        };
    }
}
