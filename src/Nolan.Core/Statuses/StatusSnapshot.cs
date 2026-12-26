using System.Collections.Immutable;

namespace Nolan.Core.Statuses;

public sealed record StatusSource(StatusGrant Grant, int StageIndex, long? StageEndsAt)
{
    public StatusStage Stage => Grant.Stages[StageIndex];

    internal static StatusSource Start(StatusGrant grant, int index, long minute)
    {
        long? duration = grant.Stages[index].DurationMinutes;
        return new StatusSource(grant, index, checked(minute + duration));
    }
}

/// <summary>模拟与诊断用的内存快照。包含被压制和暂时落选的来源，共享不可变规则。</summary>
public sealed record StatusSnapshot
{
    internal StatusSnapshot(StatusRules rules, long minute)
    {
        Rules = rules;
        CurrentMinute = minute;
    }

    public long CurrentMinute { get; internal init; }
    public ImmutableDictionary<StatusKey, StatusSource> Sources { get; internal init; } =
        ImmutableDictionary<StatusKey, StatusSource>.Empty;

    internal StatusRules Rules { get; }
    internal ImmutableHashSet<StatusKey> Acquired { get; init; } = ImmutableHashSet<StatusKey>.Empty;
}
