using System.Collections.Immutable;
using Nolan.Core.Chance;
using Nolan.Core.Decisions;
using Nolan.Core.Rules;
using Nolan.Core.Statuses;

namespace Nolan.Core.Operations;

/// <summary>仅用于模拟、诊断与内存恢复。时间与待发节点由决议队列持有。</summary>
public sealed record OperationSnapshot
{
    internal OperationSnapshot(OperationScenario scenario, ulong seed, long initialMinute)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentException.ThrowIfNullOrWhiteSpace(scenario.ActorId);
        Scenario = scenario;
        Decisions = new DecisionSnapshot(scenario.Operations.Select(x => x.Decision).Distinct(), initialMinute);
        foreach (var item in scenario.Operations)
            item.Validate();
        Plans = scenario.Operations.ToImmutableDictionary(x => x.Key);
        Rules = new RuleSession(scenario.Accounts.Select(x => x.Resource), initialMinute).Capture();
        foreach (var item in scenario.Operations)
            item.StartFinancing?.Validate(item.Start, Rules);
        Statuses = new StatusSession(scenario.Statuses, initialMinute).Capture();
        Chance = new ChanceSession(seed).Capture();
    }

    internal OperationScenario Scenario { get; }
    internal ImmutableDictionary<DecisionKey, OperationDefinition> Plans { get; }
    public DecisionSnapshot Decisions { get; internal init; }
    public RuleSnapshot Rules { get; internal init; }
    public StatusSnapshot Statuses { get; internal init; }
    public ChanceSnapshot Chance { get; internal init; }
}
