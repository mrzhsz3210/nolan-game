using Nolan.Core.Chance;
using Nolan.Core.Decisions;
using Nolan.Core.Rules;
using Nolan.Core.Statuses;
using static Nolan.Core.Decisions.DecisionBlock;

namespace Nolan.Core.Operations;

/// <summary>只在一次调用内存活。检查、计费和状态查询都绑定本次副本。</summary>
internal sealed class OperationBranch
{
    private readonly OperationSnapshot _root;
    private readonly RuleSession _rules;
    private readonly StatusSession _statuses;
    private readonly ChanceSession _chance;
    private readonly DecisionSession _decisions;
    private OperationScenario Scenario => _root.Scenario;

    internal OperationBranch(OperationSnapshot root)
    {
        _root = root;
        _rules = RuleSession.Restore(root.Rules);
        _statuses = StatusSession.Restore(root.Statuses);
        _chance = ChanceSession.RestoreForReplay(root.Chance);
        _decisions = DecisionSession.Restore(root.Decisions, Check);
    }

    internal OperationSnapshot Capture() => _root with
    {
        Rules = _rules.Capture(), Statuses = _statuses.Capture(),
        Chance = _chance.Capture(), Decisions = _decisions.Capture()
    };

    internal AccountView? Account(string accountId)
    {
        var account = Scenario.Accounts.FirstOrDefault(x => x.Resource.Id == accountId && x.IsPublic);
        if (account == null)
            return null;
        var growth = account.GrowthTargetId == null ? null : Growth(account);
        if (growth != null && growth.Contributions.Any(c => Scenario.Statuses.Any(s => s.Id == c.StatusId && !s.IsPublic)))
            growth = null;
        return new(_rules.Capture().Balances[accountId], growth);
    }

    private ModifierResult Growth(OperationAccount account)
    {
        var sources = _statuses.EffectiveSources(account.GrowthTargetId!);
        return ModifierCalculator.Calculate(account.Resource.Id, account.Resource.Growth, sources.SelectMany(x => x.Effect.Modifiers));
    }

    private RuleContext Context(string targetId)
    {
        var active = _statuses.EffectiveSources(targetId).Select(x => x.Key.StatusId).ToHashSet(StringComparer.Ordinal);
        var states = Scenario.Statuses.ToDictionary(x => x.Id, x => active.Contains(x.Id), StringComparer.Ordinal);
        return new(permissions: Scenario.Permissions, states: states);
    }

    private DecisionCheck Check(DecisionKey key, long _)
    {
        var hidden = new DecisionCheck(Scenario.ActorId, false, false);
        if (!_root.Plans.TryGetValue(key, out var plan))
            return hidden;
        var context = Context(key.TargetId);
        if (plan.VisibleWhen != null && !_rules.Check(new() { Requires = plan.VisibleWhen }, context).Success)
            return hidden;

        var eligibility = SettleStart(plan, context, commit: false);
        string? reason = eligibility.Failure == RuleFailure.InsufficientBalance &&
            Scenario.Accounts.Any(x => x.IsPublic && x.Resource.Id == eligibility.Id) ? eligibility.Id : null;
        string? assessment = plan.Incident is { } incident ? incident.Scale.Preview(incident.MajorPercent).Text : null;
        return new(Scenario.ActorId, true, eligibility.Success, reason, assessment);
    }

    private RuleResult SettleStart(OperationDefinition plan, RuleContext context, bool commit)
    {
        var batch = plan.Start;
        if (plan.StartFinancing is { } financing)
        {
            var result = financing.Prepare(_rules.Capture(), plan.Start, out batch);
            if (!result.Success)
                return result;
        }
        return commit ? _rules.Apply(batch, context) : _rules.Check(batch, context);
    }

    internal DecisionView? Query(DecisionKey key)
    {
        var view = _decisions.Query(key);
        return view is { Block: None } && _decisions.Capture().Waiting != null
            ? view with { Block = Waiting } : view;
    }

    internal DecisionBlock Start(DecisionKey key, string instanceId, DecisionStart source)
    {
        // 待答期间先处理当前问题。保留在办进度与原有障碍，不透露隐藏事项。
        if (_decisions.Capture().Waiting != null)
            return Query(key)?.Block ?? Unavailable;
        var result = _decisions.Start(key, instanceId, source);
        if (result.Block != None)
            return result.Block;
        foreach (var change in result.Changes) // 即时事项一次返回受理和结案。
            if (!Apply(change))
                return Conditions;
        return None;
    }

    internal DecisionBlock Answer(string instanceId, string stageId, string optionId)
    {
        if (_decisions.Capture().Waiting is not { } node || node.InstanceId != instanceId || node.StageId != stageId)
            return Stale;
        var incident = _root.Plans[node.Key].Incident!;
        var option = incident.Options.FirstOrDefault(x => x.Id == optionId);
        var result = _decisions.Answer(instanceId, stageId, optionId, authorized: option != null);
        if (result.Block != None)
            return result.Block;
        return _rules.Apply(option!.Result, Context(node.Key.TargetId)).Success ? None : Conditions;
    }

    internal DecisionBlock Advance(long? target)
    {
        if (_decisions.Capture().Waiting != null)
            return Waiting;

        while (true)
        {
            var state = _decisions.Capture();
            long? next = state.Next?.Minute;
            if (_statuses.NextChangeMinute is long boundary && (next == null || boundary < next))
                next = boundary;
            if (next == null || target.HasValue && next > target)
            {
                if (target == null || target == state.Timeline.CurrentMinute)
                    return None;
                next = target;
            }

            long minute = next.Value;
            // 本算例按已过区间结账，再处理该分钟的状态变更和一个决议节点。
            if (minute > state.Timeline.CurrentMinute && !SettleInterval(state, minute))
                return Conditions;
            if (state.Next?.Minute == minute)
            {
                if (!Apply(_decisions.AdvanceNext(NeedsChoice)!))
                    return Conditions;
            }
            else
                _decisions.AdvanceTo(minute);

            if (target == null || _decisions.Capture().Waiting != null)
                return None;
        }
    }

    private bool SettleInterval(DecisionSnapshot state, long minute)
    {
        var active = state.Instances.Values.Where(x => x.Outcome == null)
            .OrderBy(x => x.InstanceId, StringComparer.Ordinal)
            .SelectMany(x => _root.Plans[x.Key].Start.Costs.Where(cost => cost.Upkeep > 0)
                .Select(cost => new ActiveCost(cost, x.StartedAt)));
        var growth = Scenario.Accounts.Where(x => x.GrowthTargetId != null)
            .Select(account => new ResourceOverride(account.Resource.Id, Growth: Growth(account).Value));
        if (!_rules.AdvanceTo(minute, [.. active], Scenario.Order, new RuleContext(resources: growth)).Success)
            return false;
        _statuses.AdvanceTo(minute);
        return true;
    }

    private bool Apply(DecisionChange change)
    {
        var progress = change.Progress;
        var plan = _root.Plans[progress.Key];
        switch (change.Kind)
        {
            case DecisionChangeKind.Started:
                if (!SettleStart(plan, Context(plan.TargetId), commit: true).Success)
                    return false;
                if (plan.During != null)
                    _statuses.Apply(plan.During);
                break;
            case DecisionChangeKind.Stage:
                if (plan.Incident is { } incident && change.StageId == incident.RollStageId)
                    _chance.TryResolve(new(progress.InstanceId, incident.RollStageId), incident.MajorPercent, out _);
                break;
            case DecisionChangeKind.Finished:
                if (plan.During != null)
                    _statuses.Remove(plan.During.Key);
                if (!_rules.Apply(plan.Finish, Context(plan.TargetId)).Success)
                    return false;
                if (plan.Completed != null)
                    _statuses.Apply(plan.Completed);
                break;
        }
        return true;
    }

    // 消息留在原决议队列中。送达只读取已判定事实，绝不补抽。
    private bool NeedsChoice(DecisionNode node)
    {
        var incident = _root.Plans[node.Key].Incident!;
        if (!_chance.Capture().Results[new(node.InstanceId, incident.RollStageId)].Succeeded)
            return false;

        var context = Context(node.Key.TargetId);
        if (!incident.Options.Any(option => _rules.Check(option.Result, context).Success))
            throw new InvalidOperationException(
                $"No option can be settled for '{node.InstanceId}/{node.StageId}' at minute {node.Minute}.");
        return true;
    }
}
