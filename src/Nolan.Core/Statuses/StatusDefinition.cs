using System.Collections.Immutable;

namespace Nolan.Core.Statuses;

/// <summary>对象 ID 使用全局稳定标识。分类由内容提供，不限制国家、城市、人物等对象类型。</summary>
public readonly record struct StatusKey(string TargetId, string StatusId, string SourceId)
{
    internal void Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(TargetId);
        ArgumentException.ThrowIfNullOrWhiteSpace(StatusId);
        ArgumentException.ThrowIfNullOrWhiteSpace(SourceId);
    }
}

public enum StatusStacking { Sum, Strongest, Weighted }

/// <summary>冲突针对同一对象的指定状态。双向冲突按 Priority 降序、Id 序数升序裁决。</summary>
public sealed record StatusDefinition(
    string Id, string CategoryId, StatusStacking Stacking = StatusStacking.Sum, int Priority = 0)
{
    public ImmutableArray<string> Replaces { get; init; } = [];
    public ImmutableArray<string> Suppresses { get; init; } = [];

    // Weighted 按强度排名给出各来源的修正份额 (0, 1]。未列入的名次继续计时。
    public ImmutableArray<decimal> RankWeights { get; init; } = [];
    public bool IsPublic { get; init; } = true;
}

/// <summary>时长为空表示永久。Strength 是调用方给出的排序依据，与修正的正负无关。</summary>
public sealed record StatusStage(string Id, long? DurationMinutes = null, decimal Strength = 0)
{
    public ImmutableArray<Modifier> Modifiers { get; init; } = [];
    public ImmutableArray<string> Flags { get; init; } = [];
}

/// <summary>从当前分钟开始的阶段序列。Preexisting 表示已结算的前史，登记来源但不发取得通知。</summary>
/// <remarks>公开来源省略时使用 SourceId，内部来源须另给公开标识。</remarks>
public sealed record StatusGrant(StatusKey Key, ImmutableArray<StatusStage> Stages,
    string? PublicSourceId = null, bool Preexisting = false);

public enum StatusChangeKind { Acquired, StageChanged, Replaced, Removed, Expired }

/// <summary>仅供模拟消费。首次奖励只检查 IsFirstAcquisition，不能按生效查询或恢复次数发放。</summary>
public sealed record StatusChange(long Minute, StatusKey Key, StatusChangeKind Kind,
    string StageId, string? PreviousStageId = null, bool IsFirstAcquisition = false);

/// <summary>只含当前公开效果。名称和说明用状态、阶段和公开来源标识查内容包。</summary>
public sealed record StatusEffect(string TargetId, string StatusId, string CategoryId,
    string SourceId, string StageId, long? StageEndsAt, ImmutableArray<ModifierContribution> Modifiers);

/// <summary>决议可以查真实来源和内部条件标志。此记录不直接交给玩家。</summary>
public sealed record EffectiveStatus(StatusKey Key, ImmutableArray<string> Flags, StatusEffect Effect);
