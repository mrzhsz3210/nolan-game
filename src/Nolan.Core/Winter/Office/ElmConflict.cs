namespace Nolan.Core.Winter.Office;

/// <summary>只接收听证闭幕后的确定事实。Mandate 依次为主持敕令、实权宰相、已撤令且仍任市议会议长。</summary>
public sealed record ElmConflictInput(bool CourtWin, bool Reverse = false, bool Promised = false,
    int Mandate = 0, bool Risk = false);

public sealed record ElmConflictView
{
    public required string Stage { get; init; }
    public required string Title { get; init; }
    public required string Detail { get; init; }
    public required string Clock { get; init; }
    public required string NextDate { get; init; }
    public required string Authority { get; init; }
    public required string Outcome { get; init; }
    public required string Direction { get; init; }
    public required string CityAction { get; init; }
    public required string[] History { get; init; }
    public required string[] Documents { get; init; }
    public required string[] Positions { get; init; }
    public required string[] Slots { get; init; }
    public required string[] Accounts { get; init; }
    public required ReformChoice[] Choices { get; init; }
    public bool Closed => Stage == "closed";
    public int Phase { get; init; }
    public long Minute { get; init; }
    public long? NextMinute { get; init; }
    public bool Promised { get; init; }
    public bool CityDelivered { get; init; }
    public bool CityBroken { get; init; }
    public long? CityDueAt { get; init; }
    public bool FamilyConsent { get; init; }
    public bool CourtAccepted { get; init; }
    public bool Transferred { get; init; }
    public bool PublicFindings { get; init; }
    public bool Settled { get; init; }
    public bool Ruptured { get; init; }
    public bool LostPower { get; init; }
    public bool Partial { get; init; }
    public bool Direct { get; init; }
    public bool SpecialPermit { get; init; }
    public bool Drafted { get; init; }
    public bool Signed { get; init; }
    public bool Investigated { get; init; }
    public bool Proposed { get; init; }
    public bool BillPassed { get; init; }
    public bool Budgeted { get; init; }
    public bool PowerStruggle { get; init; }
    public bool Frozen => TakeoverAt.HasValue;
    public decimal Paid { get; init; }
    public long? DraftAt { get; init; }
    public long? SignedAt { get; init; }
    public long? DemandAt { get; init; }
    public long? SealAt { get; init; }
    public long? TakeoverAt { get; init; }
    public long? WithdrawalAt { get; init; }
    public long? TransferredAt { get; init; }
    public long? RulingAt { get; init; }
    public long? FindingsAt { get; init; }
    public string AdministrativeAction { get; init; } = "";
    public string Recipient { get; init; } = "";
    public bool CanChair { get; init; }
    public bool CanIssue { get; init; }
    public bool MustCountersign { get; init; }
    public int OrdinaryRolls { get; init; }
    public bool Objected { get; init; }
    public OrderState Routine { get; init; }
    public int Prestige { get; init; }
    public int ActiveSlots { get; init; }
    public int CrisisSlots { get; init; }
    public decimal PrimaryDays { get; init; }
    public decimal SecondaryDays { get; init; }
    public decimal CrisisDays { get; init; }
    public decimal OriginalCosts { get; init; }
    public decimal CrisisCosts { get; init; }
    public decimal CityCosts { get; init; }
    public decimal Points { get; init; }
    public decimal RailwayDays { get; init; }
    public decimal RailwayPaid { get; init; }
    public decimal Salaries { get; init; }
    public decimal Production { get; init; }
    public decimal Cash { get; init; }

    // “Either”用于读已生效的公函、继续既定进度和替场外有权者本人答复。
    public string RequiredRole(string id)
    {
        if (!Choices.Any(choice => choice.Id == id))
            throw new ArgumentException("当前没有这项决定。", nameof(id));
        return id switch
        {
            "chair" or "cabinet" or "local" or "preserve" or "recuse" or "keep" => "Ilena",
            "file" or "first" or "second" or "finish" or "consent" or "private" or "statute"
                or "investigate" or "vote" or "claim" or "wait" => "Either",
            _ => "Oswin"
        };
    }
}

public static partial class WinterOffice
{
    /// <summary>从听证的既定结果重放，未选的动作保持待答。非法、越阶段和终页以后的输入均拒绝。</summary>
    public static ElmConflictView ElmConflict(ElmConflictInput input, params string[] actions)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(actions);
        if (input.Mandate is < 0 or > 2) throw new ArgumentOutOfRangeException(nameof(input));
        return new ElmConflictSession(input).Play(actions);
    }
}

internal sealed partial class ElmConflictSession
{
    private readonly ElmConflictInput _input;
    private readonly Dictionary<string, (string Label, Action Run)> _options = [];
    private readonly List<string> _history = [];
    private string _stage, _title = "", _detail = "";
    private long? _next;

    private void Show(string title, string detail, long? next) => (_title, _detail, _next) = (title, detail, next);
    private void Offer(string id, string label, string next, Action? action = null) =>
        _options.Add(id, (label, () => { _stage = next; action?.Invoke(); }));

    private void Draw()
    {
        _options.Clear();
        switch (_stage)
        {
            case "court" or "reply" or "draft" or "signed" or "one": Orders(); break;
            case "direction" or "terms" or "task" or "final" or "authority": Crisis(); break;
            default: Transfer(); break;
        }
        if ((_options.Count == 0) != (_stage == "closed") || _options.Count > 4 ||
            _title.Length is 0 or > 20 || _detail.Length is 0 or > 142 || _next < Now ||
            _options.Values.Any(x => x.Label.Length is 0 or > 30))
            throw new InvalidOperationException($"交卷试验的待办事项有误，{_stage}。");
    }

    internal ElmConflictView Play(string[] actions)
    {
        Draw();
        foreach (var action in actions)
        {
            if (string.IsNullOrWhiteSpace(action) || !_options.TryGetValue(action, out var step))
                throw new ArgumentException($"当前不能在「{_title}」办理该项。", nameof(actions));
            step.Run();
            _history.Add($"{Stamp(Now)}  {step.Label}");
            Draw();
        }
        return Read();
    }
}
