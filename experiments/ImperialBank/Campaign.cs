using System.Collections.Immutable;
using Nolan.Core.Finance;
using Nolan.Macro;
using Nolan.Core.Winter.Economy;

namespace ImperialBank;

internal enum Phase { Cover, Counter, Receipts, Recovered, Resolved, Aftermath, Ordinary, September, October, November, December }
internal enum Audience { Sovereign, Office, Union, Household }
internal sealed record Order(string Act, int? A = null, int? B = null, int? C = null);

/// <summary>只追加已受理的指令。读档从头按同一规则重放。界面不能上传余额、案件来源或历史。</summary>
internal sealed record Campaign
{
    public Phase Stage { get; private init; } = Phase.Cover;
    public FinanceParticipation Control { get; private init; } = FinanceParticipation.Unopened;
    public FinanceMode Mode => Control.Mode ?? throw new InvalidOperationException("尚未选择办理方式。");
    public int Warrant { get; private init; }
    public Clearing? Run { get; private init; }
    public Reconciliation? Settlement { get; private init; }
    public Resolution? Exit { get; private init; }
    public MerchantClose? Shops { get; private init; }
    public int Reply { get; private init; }
    public OrdinaryClearing? Local { get; private init; }
    public Appropriation? Budget { get; private init; }
    public Refinancing? Contract { get; private init; }
    public ImmutableArray<State> Months { get; private init; } = [];
    public bool Routine => Stage >= Phase.Ordinary;
    private State? October { get; init; }

    public Campaign Do(Order order)
    {
        var (act, a, b, c) = order;
        return act switch
        {
            "open" when Stage == Phase.Cover && a is 0 or 2 or 15 && b is >= 0 and <= 2 && c == null =>
                new Campaign
                {
                    Stage = a == 0 ? Phase.Ordinary : Phase.Counter, Warrant = a.Value,
                    Control = Control.Select((FinanceMode)b.Value), Months = Economy.Prior(a == 0)
                },
            "delegate" when Stage != Phase.Cover && a is >= 0 and <= 1 && a < (int)Mode && b == null && c == null =>
                Lower((FinanceMode)a.Value),
            "pay" when Stage == Phase.Counter && a is >= 0 and <= 2 => this with
            {
                Stage = Phase.Receipts, Run = Clearing.Issue(Mode, Warrant, (RescuePriority)a.Value, b, c)
            },
            "reply" when Stage == Phase.Receipts && a is 0 or 1 && a != Reply && b == null && c == null =>
                this with { Reply = a.Value },
            "recover" when Stage == Phase.Receipts && Blank(order) => Recover(),
            "resolve" when Stage == Phase.Recovered && a is 0 or 1 && b == null && c == null =>
                this with { Stage = Phase.Resolved, Exit = Settlement!.Close(a.Value) },
            "follow" when Stage == Phase.Resolved && Blank(order) =>
                this with { Stage = Phase.Aftermath, Months = Months.Add(October!), October = null },
            "plan" when Stage == Phase.Ordinary &&
                (Mode == FinanceMode.Managed ? c == null : c is >= -1 and <= 1) =>
                Decide(Economy.Draft(Mode, a, b), c ?? 0),
            "local" when Stage == Phase.September && Mode == FinanceMode.Manual && a is >= 0 and <= 3 &&
                b == null && c == null => this with { Local = Local!.Assist(a.Value) },
            "month" when Stage is Phase.September or Phase.October or Phase.November && Blank(order) =>
                this with
                {
                    Months = Months.Add(Economy.Next(Months[^1], Mode, Budget)), Stage = Stage + 1,
                    Local = Stage == Phase.September ? Local!.Advance() : Local,
                    Contract = Contract!.Advance()
                },
            _ => throw new InvalidOperationException("原批复已经生效，或本时点无权这样办理。")
        };
    }

    private static bool Blank(Order x) => x is { A: null, B: null, C: null };

    private Campaign Lower(FinanceMode mode) => this with
    {
        Control = Control.Select(mode),
        Run = Stage == Phase.Receipts ? Run!.Lower(mode) : Run,
        Local = Local?.Delegate(mode)
    };

    private Campaign Decide(Appropriation draft, int direction) => this with
    {
        Budget = draft, Contract = Refinancing.Sign(direction), Local = OrdinaryClearing.Open(Mode),
        Months = Months.Add(Economy.Next(Months[^1], Mode, draft)), Stage = Phase.September
    };

    private Campaign Recover()
    {
        var (closed, oct, report) = Economy.Cutoff(Months[^1], Run!, Mode);
        return this with
        {
            Stage = Phase.Recovered, Settlement = Run!.NextMorning(), Months = Months.Add(closed),
            October = oct, Shops = report
        };
    }
}
