using Nolan.Core.Winter.Politics;

namespace Nolan.Core.Winter.Office;

/// <summary>只保存本篇实际选择。市政动作用“城名:编号”，交接用独立编号。日内按传入顺序执行。</summary>
public sealed record RivalStep(int Day, string Id, ulong Seed = 0);

/// <summary>
/// Day 从两令齐备当日算起。Original 为空引用时扮演奥斯温，否则是前篇封卷的原选择。
/// Events 只含当日及此前已经发生的剧情事实。OriginalEvents 只供按御前封卷预留已有支出。
/// 系统对手的行动由初始条件和相应档位重演。
/// </summary>
public sealed record ElmRivalInput(int Day, bool Closing, ElmContestStart Start, int Style = 1,
    RivalStep[]? Original = null, bool Personal = false, bool SealDelivered = false,
    ElmOrder[]? Events = null, int? OriginalStyle = null, ElmOrder[]? OriginalEvents = null);

/// <summary>后台对照。政治目标与本人已完成的经历各自判断，不含未到时刻的交接。</summary>
public sealed record ElmRivalResult(bool OswinGoal, bool IlenaGoal, bool Both, bool KeepOswinRecord,
    bool KeepIlenaRecord, bool Ruptured, long? Effective);

public sealed record ElmRivalView
{
    public required string Stage { get; init; }
    public required string Title { get; init; }
    public required string Detail { get; init; }
    public required Role Viewer { get; init; }
    public required ElmContestView Board { get; init; }
    public required ReformChoice[] Choices { get; init; }
    public required string[] History { get; init; }
    public required string[] Papers { get; init; }
    public required string[] Review { get; init; }
    public required string[] Substitutions { get; init; }
    public bool Closed => Stage == "closed";
    public bool NeedsReview => Stage == "review";
    public bool MustRestoreOriginal { get; init; }
    public int Round { get; init; }
    public string Agreement { get; init; } = "";
    public bool Signed => Agreement.Length != 0;
    public int? SignedDay { get; init; }
    public int? ForkDay { get; init; }
    public bool Forked => ForkDay.HasValue;
    public bool Compatible { get; init; }
    public bool MustReplay { get; init; }
    public int Paid { get; init; }
    public int OswinSpent { get; init; }
    public int IlenaSpent { get; init; }
    internal bool Personal { get; init; }

    /// <summary>同一份交接原件只核一次时刻。适用于两令冲突已经成立的试案。</summary>
    public ElmRivalResult Assess(TransferView transfer, bool ilenaPlayed)
    {
        ArgumentNullException.ThrowIfNull(transfer);
        if (!Closed) throw new InvalidOperationException("交接条件尚未办理完毕。");
        bool emperor = transfer.HandedOver && Signed;
        bool princess = Board.IlenaHasOffice && transfer.RetainsEligibility;
        bool retirement = transfer.HandedOver && Compatible &&
            (Viewer == Role.Oswin ? transfer.PersonalRetirement : Personal);
        return new(emperor, princess, emperor && princess, retirement, princess && ilenaPlayed, true,
            transfer.HandedOver ? transfer.Deed.Effective : null);
    }
}

public static partial class WinterOffice
{
    /// <summary>从危机起点重新推演到当前日，不使用前篇终局分布，也不合并两次行动收益。</summary>
    public static ElmRivalView Rival(ElmRivalInput input, params RivalStep[] actions)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(input.Start);
        ArgumentNullException.ThrowIfNull(actions);
        return new RivalReplay(input).Play(actions);
    }
}
