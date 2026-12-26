using System.Collections.Immutable;
using Nolan.Core.Timeline;

namespace Nolan.Core.Decisions;

/// <summary>模拟端以实例和阶段对接费用、判定及效果。StageId 为空表示结案节点。</summary>
public sealed record DecisionNode(DecisionKey Key, string InstanceId, string? StageId, long Minute);

public sealed record DecisionStageRecord(string StageId, long Minute, bool RequiresChoice, string? AnswerId = null);

public sealed record DecisionProgress(
    DecisionKey Key, string InstanceId, string HandlerId, long StartedAt, long DueAt)
{
    public ImmutableArray<DecisionStageRecord> Stages { get; internal init; } = [];
    public int Handoffs { get; internal init; }
    public DecisionOutcome? Outcome { get; internal init; }
    public long? CompletedAt { get; internal init; }
    public long? CooldownUntil { get; internal init; }
}

/// <summary>完整模拟检查点。已触发的重大事件在答复之前保留原节点，恢复时不重新判定。</summary>
public sealed record DecisionSnapshot
{
    internal DecisionSnapshot(IEnumerable<DecisionDefinition> definitions, long initialMinute)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        Timeline = new EventTimeline(initialMinute).Snapshot;
        var groups = new Dictionary<string, DecisionLimit>(StringComparer.Ordinal);
        var catalog = ImmutableDictionary.CreateBuilder<string, DecisionDefinition>(StringComparer.Ordinal);
        foreach (var definition in definitions)
        {
            ArgumentNullException.ThrowIfNull(definition);
            definition.Validate();
            if (!catalog.TryAdd(definition.Id, definition))
                throw new ArgumentException($"Duplicate decision '{definition.Id}'.", nameof(definitions));
            if (definition.Limit is not { } limit)
                continue;
            if (!groups.TryAdd(limit.GroupId, limit) && groups[limit.GroupId] != limit)
                throw new ArgumentException($"Conflicting limits for group '{limit.GroupId}'.", nameof(definitions));
        }
        Definitions = catalog.ToImmutable();
    }

    public TimelineSnapshot Timeline { get; internal init; }
    public ImmutableDictionary<string, DecisionProgress> Instances { get; internal init; }
        = ImmutableDictionary<string, DecisionProgress>.Empty;

    public DecisionNode? Waiting => Timeline.WaitingForChoice is { } item ? Nodes[item.InstanceId] : null;
    public DecisionNode? Next => Timeline.WaitingForChoice is null && Timeline.PendingEvents.Count > 0
        ? Nodes[Timeline.PendingEvents[0].InstanceId] : null;

    internal ImmutableDictionary<string, DecisionDefinition> Definitions { get; }
    internal ImmutableDictionary<DecisionKey, string> Latest { get; init; }
        = ImmutableDictionary<DecisionKey, string>.Empty;
    internal ImmutableDictionary<string, DecisionNode> Nodes { get; init; }
        = ImmutableDictionary<string, DecisionNode>.Empty;
}
