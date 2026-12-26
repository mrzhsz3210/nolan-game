using System.Collections.Immutable;
using Nolan.Core.Chance;
using Nolan.Core.Decisions;
using Nolan.Core.Statuses;
using static Nolan.Core.Decisions.DecisionBlock;

namespace Nolan.Core.Operations;

public sealed record OperationQuestion(string InstanceId, string StageId, ImmutableArray<string> Options);

/// <summary>没有关联增长指标，或有效修正含未公开来源时，不提供精确增长预览。</summary>
public sealed record AccountView(decimal Balance, ModifierResult? Growth);

/// <summary>只提供角色可见的决议、问题与账面。完整快照和推进由模拟端持有。</summary>
public interface IPlayerOperations : IPlayerDecisions
{
    long CurrentMinute { get; }
    OperationQuestion? Pending { get; }
    AccountView? Account(string accountId);
    ImmutableArray<StatusEffect> Statuses(string targetId);
    DecisionBlock Start(DecisionKey key, string instanceId, DecisionStart source = DecisionStart.Manual);
    DecisionBlock Answer(string instanceId, string stageId, string optionId);
}

/// <summary>单写入者。每条指令在相同随机输入的独立副本上执行，成功后一次提交全部模块。</summary>
public sealed class OperationSession : IPlayerOperations
{
    private OperationSnapshot _state;

    public OperationSession(OperationScenario scenario, ulong seed, long initialMinute = 0)
        : this(new OperationSnapshot(scenario, seed, initialMinute)) { }

    private OperationSession(OperationSnapshot snapshot) => _state = snapshot;
    public OperationSnapshot Capture() => _state;
    public static OperationSession RestoreForReplay(OperationSnapshot snapshot) =>
        new(snapshot ?? throw new ArgumentNullException(nameof(snapshot)));

    public static OperationSession RestoreForPlayer(OperationSnapshot snapshot, ulong newSeed)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var chance = ChanceSession.RestoreForPlayer(snapshot.Chance, newSeed);
        return new(snapshot with { Chance = chance.Capture() });
    }

    public long CurrentMinute => _state.Decisions.Timeline.CurrentMinute;

    public OperationQuestion? Pending => _state.Decisions.Waiting is { } waiting
        ? new(waiting.InstanceId, waiting.StageId!, [.. _state.Plans[waiting.Key].Incident!.Options.Select(x => x.Id)])
        : null;

    public DecisionView? Query(DecisionKey key) => new OperationBranch(_state).Query(key);

    public ImmutableArray<StatusEffect> Statuses(string targetId) => StatusSession.Restore(_state.Statuses).Query(targetId);

    public AccountView? Account(string accountId) => new OperationBranch(_state).Account(accountId);

    public DecisionBlock Start(DecisionKey key, string instanceId, DecisionStart source = DecisionStart.Manual) =>
        Commit(branch => branch.Start(key, instanceId, source));

    public DecisionBlock Answer(string instanceId, string stageId, string optionId) =>
        Commit(branch => branch.Answer(instanceId, stageId, optionId));

    /// <summary>处理下一个状态边界或决议节点。可停在同刻的判定与送达之间。</summary>
    /// <exception cref="InvalidOperationException">待送达的问题没有可结算的选项，保留本次调用前的状态。</exception>
    public DecisionBlock AdvanceNext() => Commit(branch => branch.Advance(null));

    /// <summary>含目标分钟。新问题送达时提前停下，继续推进前必须先答复。</summary>
    /// <exception cref="InvalidOperationException">待送达的问题没有可结算的选项，回退整次快进。</exception>
    public DecisionBlock AdvanceTo(long targetMinute)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(targetMinute, CurrentMinute);
        return Commit(branch => branch.Advance(targetMinute));
    }

    private DecisionBlock Commit(Func<OperationBranch, DecisionBlock> execute)
    {
        var branch = new OperationBranch(_state);
        var result = execute(branch);
        if (result == None)
            _state = branch.Capture();
        return result;
    }
}
