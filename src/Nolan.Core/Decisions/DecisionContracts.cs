using System.Collections.Immutable;

namespace Nolan.Core.Decisions;

/// <summary>调用方从当前角色、权限、目标和资源重新计算。两个可选键只取自允许公开的文案。</summary>
public sealed record DecisionCheck(
    string ActorId, bool Visible, bool CanStart, string? PublicReasonKey = null, string? AssessmentKey = null);

public enum DecisionBlock
{
    None, Unavailable, Conditions, InProgress, AlreadyFinished, CoolingDown, AtCapacity,
    InvalidInstance, InvalidStart, Denied, Stale, Waiting
}

public sealed record ActiveDecisionView(
    string InstanceId, string HandlerId, long StartedAt, long DueAt, long ElapsedMinutes, string? WaitingStageId);

public sealed record DecisionView(
    DecisionKey Key, DecisionKind Kind, long DurationMinutes, bool AllowAutomatic, DecisionBlock Block,
    string? PublicReasonKey, string? AssessmentKey, long? CooldownUntil, ActiveDecisionView? Active);

/// <summary>仅供角色查询。不存在和未出现的事项都返回 null。</summary>
public interface IPlayerDecisions
{
    DecisionView? Query(DecisionKey key);
}

public enum DecisionChangeKind { Started, Stage, Answered, HandedOff, Finished }

/// <summary>只交给模拟端的新变化。交办收益仅处理 FirstHandoff，回答不会再次发出阶段通知。</summary>
public sealed record DecisionChange(DecisionChangeKind Kind, DecisionProgress Progress, long Minute)
{
    public bool FirstHandoff => Kind == DecisionChangeKind.HandedOff && Progress.Handoffs == 1;
    public string? StageId => Kind is DecisionChangeKind.Stage or DecisionChangeKind.Answered
        ? Progress.Stages[^1].StageId : null;
}

public sealed record DecisionResult(DecisionBlock Block, ImmutableArray<DecisionChange> Changes);
