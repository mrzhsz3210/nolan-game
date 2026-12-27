using static Nolan.Core.Winter.Office.ChancellorTrialData;

namespace Nolan.Core.Winter.Office;

public static partial class WinterOffice
{
    public static ReformView GovernmentCase(params string[] actions) => new MinistryExperiment().Play(actions);
}

/// <summary>两个独立的冬赈对照按当前选择重放。每个动作恰好增添一条记录，终页没有动作。</summary>
internal abstract class OfficeExperiment
{
    private readonly Dictionary<string, (string Label, Action Change)> _actions = [];
    private readonly List<string> _history = [];
    private string _title = "", _detail = "";
    protected string Page { get; private set; } = "basis";
    protected WinterGovernment Office { get; set; } = null!;

    protected abstract void Describe();
    protected abstract string Title { get; }
    protected abstract string Preamble { get; }
    protected virtual void Begin() { }

    protected void Show(string title, string detail) => (_title, _detail) = (title, detail);
    protected void Go(string page) => Page = page;
    protected void Offer(string id, string label, string next, Action? change = null) =>
        _actions.Add(id, (label, () => { Page = next; change?.Invoke(); }));
    protected void Finish(string id, string label, string title, Func<string> result) =>
        Offer(id, label, "end", () => Show(title, result()));

    private void Basis()
    {
        Show(Title, Preamble);
        void Role(string id, string label, GoverningBasis basis) => Offer(id, label, "cases", () =>
        {
            Office = new(basis);
            Begin();
        });
        Role("decree", "主持敕令仍有效", GoverningBasis.Decree);
        Role("limited", "有限行政宰相", GoverningBasis.Limited);
        Role("executive", "实权行政宰相", GoverningBasis.Executive);
        Role("cabinet", "责任内阁宰相", GoverningBasis.Cabinet);
    }

    private void Draw()
    {
        _actions.Clear();
        if (Page == "basis") Basis();
        else if (Page != "end") Describe();
        if ((_actions.Count == 0) != (Page == "end") || _actions.Count > 4 ||
            _title.Length is 0 or > 20 || _detail.Length is 0 or > 142 ||
            _actions.Values.Any(v => v.Label.Length is 0 or > 30))
            throw new InvalidOperationException($"页面不符合约定 {Page} {_title} {_detail.Length}。");
    }

    public ReformView Play(string[] steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        Draw();
        foreach (string id in steps)
        {
            if (string.IsNullOrWhiteSpace(id) || !_actions.TryGetValue(id, out var action))
                throw new ArgumentException($"这一步不能在「{_title}」办理。", nameof(steps));
            action.Change();
            _history.Add(action.Label);
            Draw();
        }
        return new(_title, _detail, [.. _history], [.. _actions.Select(p => new ReformChoice(p.Key, p.Value.Label))]);
    }

    protected static string At(long minute) =>
        $"{DecreeSession.DateAt(minute):M 月 d 日} {minute % 1440 / 60:00}:{minute % 60:00}";

    protected void SignHold()
    {
        Require(Office.HoldBalance() && Office.Order!.Dissent.Contains(Ministry.Finance));
        Office.AdvanceTo(Office.Order!.DueAt!.Value);
        Require(Office.Order.State == OrderState.Completed && Office.Investigate(true));
    }
}
