using System.Collections.Immutable;
using Nolan.Core.Chance;
using Nolan.Core.Decisions;
using Nolan.Core.Finance;
using Nolan.Core.Rules;
using Nolan.Core.Statuses;

namespace Nolan.Core.Operations;

/// <summary>指定增长来源时，以账户 ID 为指标，采用该对象当前生效的修正。</summary>
public sealed record OperationAccount(ResourceAccount Resource, bool IsPublic, string? GrowthTargetId = null);

public sealed record OperationOption(string Id, RuleBatch Result);

/// <summary>判定和送达分别引用决议阶段。两者可以同刻，判定必须排在送达之前。</summary>
public sealed record OperationIncident(string RollStageId, string ReportStageId, decimal MajorPercent,
    ChanceScale Scale, ImmutableArray<OperationOption> Options);

/// <summary>一个目标上的办理方案。办理期间的状态由该方案独占来源，结束时移除。</summary>
public sealed record OperationDefinition(DecisionDefinition Decision, string TargetId)
{
    public DecisionKey Key => new(Decision.Id, TargetId);
    public Condition? VisibleWhen { get; init; }
    public RuleBatch Start { get; init; } = new();
    public TreasuryFacility? StartFinancing { get; init; }
    public StatusGrant? During { get; init; }
    public OperationIncident? Incident { get; init; }
    public RuleBatch Finish { get; init; } = new();
    public StatusGrant? Completed { get; init; }

    internal void Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(TargetId);
        if (Decision.Outcome is null || Decision.Stages.Any(s =>
            s.Id == Incident?.ReportStageId ? s.RequiresChoice is not null : s.RequiresChoice is not false))
            throw new ArgumentException($"Expected a fixed outcome and only the configured report choice for '{Key}'.");
        if (Finish.Costs.Any(c => c.Upkeep != 0))
            throw new ArgumentException($"Only start costs can recur for '{Key}'.");
        if (Incident is not { } incident)
            return;

        var stages = Decision.Stages.Select(x => x.Id).ToArray();
        int roll = Array.IndexOf(stages, incident.RollStageId);
        int report = Array.IndexOf(stages, incident.ReportStageId);
        if (roll < 0 || report <= roll || incident.Options.IsDefaultOrEmpty)
            throw new ArgumentException($"Invalid incident stages or missing options for '{Key}'.");
        incident.Scale.Preview(incident.MajorPercent);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var option in incident.Options)
            if (string.IsNullOrWhiteSpace(option.Id) || !ids.Add(option.Id) || option.Result.Costs.Any(c => c.Upkeep != 0))
                throw new ArgumentException($"Invalid incident option for '{Key}'.");
    }
}

public sealed record OperationScenario(string ActorId, ImmutableArray<string> Permissions,
    ImmutableArray<OperationAccount> Accounts, ImmutableArray<StatusDefinition> Statuses,
    ImmutableArray<OperationDefinition> Operations, SettlementOrder Order);
