using System.Collections.Immutable;

namespace Nolan.Core.Timeline;

/// <summary>调度器在一次操作结束时的只读状态。保留此对象即可独立恢复进度。</summary>
public sealed record TimelineSnapshot
{
    internal TimelineSnapshot(long initialMinute) => CurrentMinute = initialMinute;

    public long CurrentMinute { get; internal init; }

    /// <summary>当前分钟内最后发出的序号，本分钟尚未发出事件时为空。</summary>
    public int? LastOrder { get; internal init; }

    /// <summary>已发出且尚未确认的事件，已从待发队列中移出。</summary>
    public TimelineEvent? WaitingForChoice { get; internal init; }

    public IReadOnlyList<TimelineEvent> PendingEvents => Queue;

    internal ImmutableList<TimelineEvent> Queue { get; init; } = ImmutableList<TimelineEvent>.Empty;

    internal ImmutableHashSet<string> UsedIds { get; init; } =
        ImmutableHashSet.Create<string>(StringComparer.Ordinal);
}
