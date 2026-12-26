namespace Nolan.Core.Timeline;

/// <summary>仅由调用方推进的分钟级事件队列。每次操作完成后可读取 Snapshot。</summary>
public sealed class EventTimeline
{
    // 位置只用于安排时的排序和冲突检查。公开队列查询保留事件本身的相等语义。
    private static readonly IComparer<TimelineEvent> ByPosition = Comparer<TimelineEvent>.Create(
        (a, b) => (a.DueMinute, a.Order).CompareTo((b.DueMinute, b.Order)));

    public EventTimeline(long initialMinute = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(initialMinute);
        Snapshot = new TimelineSnapshot(initialMinute);
    }

    /// <summary>从已有快照恢复。原时间线与恢复出的时间线可以分别继续运行。</summary>
    public EventTimeline(TimelineSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        Snapshot = snapshot;
    }

    public TimelineSnapshot Snapshot { get; private set; }

    /// <summary>分钟和序号均为非负数。可在当前分钟内追加游标之后的预约。</summary>
    /// <exception cref="ArgumentException">实例 ID 为空或已使用，位置无效、已过或已占用。</exception>
    public void Schedule(TimelineEvent item)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentException.ThrowIfNullOrWhiteSpace(item.InstanceId);
        ArgumentOutOfRangeException.ThrowIfNegative(item.Order);
        ArgumentOutOfRangeException.ThrowIfLessThan(item.DueMinute, Snapshot.CurrentMinute);
        if (item.DueMinute == Snapshot.CurrentMinute && item.Order <= Snapshot.LastOrder)
            throw new ArgumentException("The event position has already passed.", nameof(item));
        if (Snapshot.UsedIds.Contains(item.InstanceId))
            throw new ArgumentException("The instance ID is already in use.", nameof(item));

        int index = Snapshot.Queue.BinarySearch(item, ByPosition);
        if (index >= 0)
            throw new ArgumentException("The minute and order are already occupied.", nameof(item));

        Snapshot = Snapshot with
        {
            Queue = Snapshot.Queue.Insert(~index, item),
            UsedIds = Snapshot.UsedIds.Add(item.InstanceId)
        };
    }

    /// <summary>只发出下一项。等待选择或队列为空时返回 null，游标不动。</summary>
    public TimelineEvent? AdvanceNext() => TakeNext(long.MaxValue);

    /// <summary>按顺序发出截至目标分钟的事件，包含目标分钟。需要选择时立即停在该事件上。</summary>
    /// <exception cref="ArgumentOutOfRangeException">目标早于当前分钟，包括等待选择时。</exception>
    public IReadOnlyList<TimelineEvent> AdvanceTo(long targetMinute)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(targetMinute, Snapshot.CurrentMinute);

        List<TimelineEvent> emitted = [];
        while (TakeNext(targetMinute) is { } item)
            emitted.Add(item);

        if (Snapshot.WaitingForChoice is null && Snapshot.CurrentMinute < targetMinute)
            Snapshot = Snapshot with { CurrentMinute = targetMinute, LastOrder = null };

        return emitted.AsReadOnly();
    }

    /// <summary>仅确认当前等待的实例。成功后由调用方再次推进，不自动发出下一项。</summary>
    public bool TryConfirmChoice(string? instanceId)
    {
        if (Snapshot.WaitingForChoice is not { } waiting || waiting.InstanceId != instanceId)
            return false;

        Snapshot = Snapshot with { WaitingForChoice = null };
        return true;
    }

    private TimelineEvent? TakeNext(long targetMinute)
    {
        if (Snapshot.WaitingForChoice is not null || Snapshot.Queue.IsEmpty)
            return null;

        var next = Snapshot.Queue[0];
        if (next.DueMinute > targetMinute)
            return null;

        Snapshot = Snapshot with
        {
            CurrentMinute = next.DueMinute,
            LastOrder = next.Order,
            Queue = Snapshot.Queue.RemoveAt(0),
            WaitingForChoice = next.RequiresChoice ? next : null
        };
        return next;
    }
}
