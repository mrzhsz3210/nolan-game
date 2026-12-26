using System.Collections.Immutable;

namespace Nolan.Core.Decisions;

/// <summary>各入口共用同一事项和目标。办理人和入口均不参与事务标识。</summary>
public readonly record struct DecisionKey(string DefinitionId, string TargetId);

public enum DecisionKind { Standard, Routine, Deadline }
public enum DecisionStart { Manual, AcceptTask, Automatic }
public enum DecisionOutcome { Success, Partial, Failure }

/// <summary>相对受理时刻的分钟数。RequiresChoice 为空时，由模拟端在到达该节点时判定。</summary>
public sealed record DecisionStage(string Id, long OffsetMinutes, bool? RequiresChoice = false);

/// <summary>默认按事项与目标计时。可指定同一事项跨目标共用、从受理起算及失败时的时长。</summary>
public sealed record DecisionCooldown(
    long Minutes, bool SharedAcrossTargets = false, bool FromStart = false, long? FailureMinutes = null);

/// <summary>同组共用办理能力。上限为一时互斥，可进一步按目标划分。</summary>
public sealed record DecisionLimit(string GroupId, int Maximum, bool PerTarget = false);

/// <summary>时长为零时立即结算。Outcome 为空时须在结案时提供结果。只有指定正冷却的事项可重复。</summary>
public sealed record DecisionDefinition(
    string Id,
    long DurationMinutes,
    DecisionOutcome? Outcome,
    ImmutableArray<DecisionStage> Stages,
    DecisionKind Kind = DecisionKind.Standard,
    bool AllowAutomatic = false,
    bool AllowHandoff = false,
    DecisionCooldown? Cooldown = null,
    DecisionLimit? Limit = null)
{
    internal void Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(Id);
        if (!Enum.IsDefined(Kind) || Outcome is { } outcome && !Enum.IsDefined(outcome))
            throw new ArgumentException($"Unknown kind or outcome for '{Id}'.");
        if (DurationMinutes < 0 || DurationMinutes == 0 && (Kind == DecisionKind.Deadline || !Stages.IsDefaultOrEmpty))
            throw new ArgumentException($"Invalid duration for '{Id}'.");
        if (Cooldown is { Minutes: <= 0 } or { FailureMinutes: <= 0 })
            throw new ArgumentException($"Cooldown must be positive for '{Id}'.");
        if (AllowAutomatic && (Kind != DecisionKind.Routine || Cooldown is null))
            throw new ArgumentException($"Only repeatable routine decisions can be automatic: '{Id}'.");
        if (Limit is not null && (string.IsNullOrWhiteSpace(Limit.GroupId) || Limit.Maximum <= 0))
            throw new ArgumentException($"Invalid parallel limit for '{Id}'.");

        if (Stages.IsDefault)
            throw new ArgumentException($"Missing stages for '{Id}'.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        long previous = 0;
        foreach (var stage in Stages)
        {
            if (stage is null || string.IsNullOrWhiteSpace(stage.Id) || !ids.Add(stage.Id) ||
                stage.OffsetMinutes < previous || stage.OffsetMinutes > DurationMinutes)
                throw new ArgumentException($"Invalid, duplicate or unordered stage for '{Id}'.");
            previous = stage.OffsetMinutes;
        }
    }
}
