namespace Nolan.Core.Winter.Office;

/// <summary>
/// 封卷交涉、订单与留档分别由上游给出。查阅侧只能看到 ElmVoteView。
/// 当年是否已经发单、保留了什么材料，均不得由票数、工程开工或冬赈转款推定。
/// </summary>
public sealed record ElmVoteInput(string Deal, bool OrderAwarded, bool ReceiptKept, bool AgreementKept,
    bool Broken = true, bool Chair = true, bool Mandate = true, bool AllowWithdrawal = false);

public sealed record ElmVoteView(string Title, string Detail, string[] History, ReformChoice[] Choices, bool Closed,
    bool PayeeKnown, bool AgreementKnown, bool Investigated, bool Proven, bool MayRefer, bool Referred, string[] Papers)
{
    public long Minutes { get; init; }
    public decimal Points { get; init; }
    public bool Working { get; init; }
    public bool OriginalsHeld { get; init; }
}

public static partial class WinterOffice
{
    /// <summary>从伊蕾娜案头重演核查。旧案和本次演练的选择分开读取，原案不会再记票或转款。</summary>
    public static ElmVoteView LastVote(ElmVoteInput input, params string[] actions)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(actions);
        if (input.Deal is not ("" or "open" or "favor" or "talk" or "none"))
            throw new ArgumentException("不认识这份封卷的交涉记录。", nameof(input));
        var review = new ElmVoteReview(input);
        foreach (var action in actions) review.Choose(action);
        return review.View();
    }
}

internal sealed class ElmVoteReview
{
    private const string Inquiry = "bargain", Payment = "freight-receipt", Agreement = "freight-note";
    private readonly AdministrativeDesk _desk = new([
        new(Inquiry, AdministrativeDesk.Day, [], [], Cost: 2, CrownInquiry: true)
    ], 6);
    private readonly OfficeDossier _papers;
    private readonly ProcurementRecord _prior;
    private readonly bool _allowWithdrawal;
    private readonly List<string> _history = [];
    private bool _checkedPayment, _searched, _proven, _referred, _closed;
    private bool Investigated => _desk.IsCompletedCrownInquiry(Inquiry);
    private bool Working => _desk.Running(Inquiry) && !_desk.Transferred(Inquiry);
    private bool PaidToKnownParty => _prior.ContractAwarded && _papers.Receipt(Payment) != null;
    private bool KnowsAgreement => _papers.Receipt(Agreement) != null;
    private bool MayRefer => !_closed && _proven && _desk.InquiryMandate &&
        _desk.Mandate.Holds(Power.Petition) && _papers.CanUseOriginal(Payment, _desk.Mandate) &&
        _papers.CanUseOriginal(Agreement, _desk.Mandate);

    internal ElmVoteReview(ElmVoteInput input)
    {
        _desk.SetAuthority(input.Chair, input.Broken, input.Mandate);
        _allowWithdrawal = input.AllowWithdrawal;
        bool favor = input.Deal == "favor";
        bool kept = favor && input.AgreementKept;
        // 从核查开始计时。0 只表示此前已存留，不为旧案补造签发日期。
        _prior = new(favor, input.OrderAwarded, null, kept ? 0 : null, null);
        List<OfficePaper> available = [];
        if (input.OrderAwarded && input.ReceiptKept)
            available.Add(new(Payment, "承运款回单 · 收款人可核", "irena", 0, 60, RecordSource.PayeeTrace));
        if (kept)
            available.Add(new(Agreement, "封存的约定原件 · 以承运便利换支持", "irena", 0,
                AdministrativeDesk.Day + 60, RecordSource.None, PaperRoute.Sealed));
        _papers = new("irena", available);
    }

    private IEnumerable<ReformChoice> Choices()
    {
        if (_closed) yield break;
        if (Working)
            yield return new("finish", "办完这一日的专项核查");
        else
        {
            if (!_checkedPayment && _desk.Mandate.CanRead(false))
                yield return new("receipt", "查承运款回单 · 4 点");
            if (_desk.Inspect(Inquiry) == OfficeBlock.None)
                yield return new("start", "专查奥斯温参与的交易 · 2 点");
            if (Investigated && !_searched && _desk.Chair && _desk.InquiryMandate)
                yield return new("trace", "按专项授权查找当年约定");
            if (MayRefer) yield return new("refer", "将两件原件连同核查结果密呈");
            yield return new("close", "就手头材料归档");
        }
        if (_allowWithdrawal && _desk.Chair && _desk.FormalBreak)
            yield return new("withdraw", "另作对照 · 此刻撤令生效");
    }

    internal void Choose(string action)
    {
        var choice = Choices().FirstOrDefault(x => x.Id == action) ??
            throw new ArgumentException("当前阶段或职权不允许这一步。", nameof(action));
        switch (action)
        {
            case "receipt":
                if (_desk.Request(OfficeAction.CheckContract, Payment) != OfficeBlock.None)
                    throw new InvalidOperationException("普通调账未经受理。");
                _checkedPayment = true;
                _desk.AdvanceTo(_desk.Minute + 60);
                _papers.Receive(Payment, _desk.Minute, _desk.Mandate);
                break;
            case "start":
                if (_desk.Start(Inquiry) != OfficeBlock.None) throw new InvalidOperationException("专项未获准。");
                break;
            case "finish":
                _desk.AdvanceTo(_desk.Minute + AdministrativeDesk.Day);
                if (!Investigated) throw new InvalidOperationException("专项未完成。");
                break;
            case "trace":
                _searched = true;
                _desk.AdvanceTo(_desk.Minute + 60);
                _papers.Receive(Agreement, _desk.Minute, _desk.Mandate, unsealed: true);
                break;
            case "withdraw":
                _desk.SetAuthority(false, _desk.FormalBreak, false);
                _papers.ReturnOriginal(Payment);
                _papers.ReturnOriginal(Agreement);
                break;
            case "refer":
                _referred = _closed = true;
                _papers.ReturnOriginal(Payment);
                _papers.ReturnOriginal(Agreement);
                break;
            case "close":
                _closed = true;
                break;
        }
        var record = _prior with { PaymentSeen = _papers.Receipt(Payment), AgreementSeen = _papers.Receipt(Agreement) };
        _proven |= record.ExchangeProven(_desk, Inquiry);
        _history.Add(choice.Label);
    }

    private string Findings()
    {
        if (_proven) return "回单和原件相互印证，已查实承运便利与议员支持之间的交换。";
        string payment = !_checkedPayment ? "" : PaidToKnownParty ? "回单只证明承运款付给了谁。" :
            "未取得对应的承运款回单，无法核实收款人。";
        string agreement = !_searched ? "" : KnowsAgreement ? "原件载有私下承诺，尚无付款依据证明履行。" :
            "未取得足以证明私下交换的约定原件。";
        return payment + agreement;
    }

    internal ElmVoteView View()
    {
        (string title, string detail) = _referred ? ("密呈已送出", "原件随呈件交出，尚无公开或处分决定。") :
            _closed ? ("旧案核查封卷", "只记录本次取得的材料。旧表决、旧拨付不变。") :
            !_desk.Chair ? ("中央调阅权已停", (_desk.Transferred(Inquiry) ? "在办专项交接，未自行办完。" : "") +
                "已知事实保留，不能再凭旧敕调取或动用原件。") :
            !_desk.FormalBreak ? ("承运人的账", "兄妹尚未正式决裂。只可按普通程序核查付款，不能转入针对奥斯温本人的调查。") :
            !_desk.InquiryMandate ? ("专项未获授权", "兄妹已经决裂。只可核对普通合同，没有查奥斯温本人的专项权限。") :
            Working ? ("主持席 · 在办", "专项占用一个主持席一日。办完后仍须另调原件。") :
            MayRefer ? ("两份材料摊在桌上", "可依现有权限密呈，不能改写旧表决或再次付款。") :
            Investigated ? ("核查已办完", "核查经过和实际签收的凭证分别入卷。") :
            ("那一票", "兄妹已经决裂。普通调账和针对奥斯温的专项分别办理。票数相同也须各查凭据。");
        return new(title, detail + Findings(), [.. _history], [.. Choices()], _closed, PaidToKnownParty,
            KnowsAgreement, Investigated, _proven, MayRefer, _referred, [.. _papers.Titles])
        {
            Points = _desk.PoliticalPoints, Minutes = _desk.Minute, Working = Working,
            OriginalsHeld = _papers.HasOriginal(Payment) || _papers.HasOriginal(Agreement)
        };
    }
}
