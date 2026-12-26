using System.Collections.Immutable;

namespace Nolan.Core.Chance;

/// <summary>一次决议实例内的一个判定阶段。两个标识分别区分大小写。</summary>
public readonly record struct ChanceId(string InstanceId, string StageId);

/// <summary>仅供模拟与诊断。保留判定当时的百分数。</summary>
public readonly record struct ChanceResult(decimal SuccessPercent, bool Succeeded);

/// <summary>已判定即入快照，消息是否送达由调度端另行记录。</summary>
public sealed record ChanceSnapshot
{
    internal ChanceSnapshot(ulong seed) => Seed = seed;

    public ulong Seed { get; internal init; }
    public ImmutableDictionary<ChanceId, ChanceResult> Results { get; internal init; }
        = ImmutableDictionary<ChanceId, ChanceResult>.Empty;
}

/// <summary>单写入者。仅在实际判定时调用 TryResolve，预览使用 ChanceScale。</summary>
public sealed class ChanceSession
{
    private ChanceSnapshot _state;

    public ChanceSession(ulong seed) : this(new ChanceSnapshot(seed)) { }

    private ChanceSession(ChanceSnapshot state) => _state = state;

    public ChanceSnapshot Capture() => _state;

    /// <summary>复现或试算时保留原种子。副本可独立推进，放弃副本即可回滚。</summary>
    public static ChanceSession RestoreForReplay(ChanceSnapshot snapshot) =>
        new(snapshot ?? throw new ArgumentNullException(nameof(snapshot)));

    /// <summary>玩家读档时由入口注入新种子，只影响尚未判定的阶段。</summary>
    public static ChanceSession RestoreForPlayer(ChanceSnapshot snapshot, ulong newSeed)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return new ChanceSession(snapshot with { Seed = newSeed });
    }

    /// <summary>
    /// successPercent 为 0 至 100 的百分数，抽样值严格小于它时成功。
    /// 仅首次判定返回 true，调用方据此结算一次。重复提交返回 false 和原结果，
    /// 即使当前成功率已经改变。成功与否读取 result.Succeeded。
    /// </summary>
    public bool TryResolve(ChanceId id, decimal successPercent, out ChanceResult result)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id.InstanceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(id.StageId);
        ChanceRoll.ValidatePercent(successPercent);
        if (_state.Results.TryGetValue(id, out result))
            return false;

        result = new ChanceResult(successPercent, ChanceRoll.Succeeds(_state.Seed, id, successPercent));
        _state = _state with { Results = _state.Results.Add(id, result) };
        return true;
    }
}
