namespace Nolan.Core.Winter.Politics;

/// <summary>一份危机起点。双方政治点为这次调度的预留额，另册既有支出不得重复计入。</summary>
public sealed record ElmContestStart(int OswinPoints = 20, int IlenaPoints = 20,
    bool IlenaHasOffice = true, bool ElmDeferral = true, int ElmDelivered = 1000, bool CityPromise = false);

/// <summary>日 0 起，同日保留提交次序。普通交涉用 Seed，历史重放保留原值。</summary>
public sealed record ElmOrder(int Day, string Role, string City, string Id, ulong Seed = 0)
{
    // 跨篇调度核实原篇来访确已发生后派生。界面、外部存档都不能自行授予这一例外。
    internal bool PreserveVisit { get; init; }
    // 须由同一城市、同一条件的原篇御前回执提供。不从结局反推当时答复。
    internal bool? PriorAnswer { get; init; }
    internal int? PriorConditions { get; init; }
}

public sealed record ElmMove(string Id, string Label, int Cost, string Direction, bool Available, int Cooldown,
    string Reason);

public sealed record ElmReceipt(int Day, string Role, string City, string Id, string Text)
{
    public int Cost { get; init; }
    public int Gain { get; init; }
    public bool? Agreed { get; init; }
    internal int? Conditions { get; init; }
}

/// <summary>Pie 只供画扇区。文字显示 Lead、Description 和各项行动的方向，不显示具体比例或差额。</summary>
public sealed record ElmTown(string Name, string Interest, string Lead, string Description, ElmPie Pie,
    ElmMove[] Moves, ElmMove[] Talks, string Reply)
{
    /// <summary>最近一次实际转移的方向。不披露转移量、对手调令或未收到的答复。</summary>
    public string Trend { get; init; } = "";
}

public sealed record ElmPledge(string City, string Role, string Text, int Day, int Due, string Status,
    int? Completed, bool Warning, string Consequence);

public sealed record ElmContestView(int Day, string Role, int Points, int Oswin, int Ilena, int Neutral,
    ElmTown[] Cities, ElmReceipt[] Receipts)
{
    public bool Active { get; init; }
    public bool IlenaHasOffice { get; init; }
    public ElmPledge[] Pledges { get; init; } = [];
    public string Spirit => Active ? "宪政危机" : "";
}

/// <summary>精确三方比例。并列只影响全国计数，不能把本城改为全数中立。</summary>
public sealed record ElmPie
{
    public decimal Oswin { get; }
    public decimal Ilena { get; }
    public decimal Neutral { get; }

    public ElmPie(decimal oswin, decimal ilena, decimal neutral)
    {
        if (oswin is < 0 or > 100 || ilena is < 0 or > 100 || neutral is < 0 or > 100 ||
            oswin + ilena + neutral != 100)
            throw new ArgumentException("City shares must be nonnegative and total one hundred.");
        (Oswin, Ilena, Neutral) = (oswin, ilena, neutral);
    }

    public string Lead => Oswin > Ilena && Oswin > Neutral ? "Oswin" :
        Ilena > Oswin && Ilena > Neutral ? "Ilena" : "Neutral";

    public decimal Share(string party) => party switch
    {
        "Oswin" => Oswin, "Ilena" => Ilena, "Neutral" => Neutral,
        _ => throw new ArgumentException("Unknown party.", nameof(party))
    };

    public ElmPie Move(string from, string to, decimal requested)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(requested);
        if (from == to) throw new ArgumentException("The source and destination must differ.");
        decimal amount = Math.Min(Share(from), requested);
        _ = Share(to);
        decimal Change(string party) => party == from ? -amount : party == to ? amount : 0;
        return new(Oswin + Change("Oswin"), Ilena + Change("Ilena"), Neutral + Change("Neutral"));
    }
}
