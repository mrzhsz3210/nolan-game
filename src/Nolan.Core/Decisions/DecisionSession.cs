using System.Collections.Immutable;
using Nolan.Core.Timeline;
using static Nolan.Core.Decisions.DecisionBlock;
using static Nolan.Core.Decisions.DecisionChangeKind;

namespace Nolan.Core.Decisions;

/// <summary>
/// 单写入者。检查函数绑定当前模拟副本，读档时重新提供。跨模块结算在副本上按通知顺序进行，
/// 各方成功后由整合方一起提交。角色只取得 IPlayerDecisions。
/// </summary>
public sealed class DecisionSession : IPlayerDecisions
{
    private readonly Func<DecisionKey, long, DecisionCheck> _check;
    private DecisionSnapshot _state;

    public DecisionSession(IEnumerable<DecisionDefinition> definitions, Func<DecisionKey, long, DecisionCheck> check,
        long initialMinute = 0) : this(new DecisionSnapshot(definitions, initialMinute), check) { }

    private DecisionSession(DecisionSnapshot state, Func<DecisionKey, long, DecisionCheck> check)
    {
        _state = state ?? throw new ArgumentNullException(nameof(state));
        _check = check ?? throw new ArgumentNullException(nameof(check));
    }

    public DecisionSnapshot Capture() => _state;

    public static DecisionSession Restore(DecisionSnapshot snapshot, Func<DecisionKey, long, DecisionCheck> check) =>
        new(snapshot, check);

    private long Now => _state.Timeline.CurrentMinute;

    public DecisionView? Query(DecisionKey key) => Inspect(key, out _);

    private DecisionView? Inspect(DecisionKey key, out string actorId)
    {
        actorId = string.Empty;
        if (string.IsNullOrWhiteSpace(key.DefinitionId) || string.IsNullOrWhiteSpace(key.TargetId) ||
            !_state.Definitions.TryGetValue(key.DefinitionId, out var definition))
            return null;
        var check = _check(key, Now);
        if (!check.Visible)
            return null;
        actorId = check.ActorId;

        var last = _state.Latest.TryGetValue(key, out var id) ? _state.Instances[id] : null;
        ActiveDecisionView? active = null;
        if (last is { Outcome: null })
            active = new(last.InstanceId, last.HandlerId, last.StartedAt, last.DueAt, Now - last.StartedAt,
                _state.Waiting is { } pending && pending.Key == key ? pending.StageId : null);

        // 每个目标只需查最近一次办理。更早的冷却在该次受理前就已结束。
        var latest = _state.Latest.Values.Select(value => _state.Instances[value]);
        long? until = definition.Cooldown is { SharedAcrossTargets: true }
            ? latest.Where(x => x.Key.DefinitionId == key.DefinitionId).Max(x => x.CooldownUntil)
            : last?.CooldownUntil;
        if (until <= Now)
            until = null;

        DecisionBlock block = None;
        if (active is not null)
            block = InProgress;
        else if (last is not null && definition.Cooldown is null)
            block = AlreadyFinished;
        else if (!check.CanStart || string.IsNullOrWhiteSpace(actorId))
            block = Conditions;
        else if (until is not null)
            block = CoolingDown;
        else if (definition.Limit is { } limit && latest.Count(x => x.Outcome is null &&
            (!limit.PerTarget || x.Key.TargetId == key.TargetId) &&
            _state.Definitions[x.Key.DefinitionId].Limit == limit) >= limit.Maximum)
            block = AtCapacity;

        return new(key, definition.Kind, definition.DurationMinutes, definition.AllowAutomatic, block,
            block == Conditions ? check.PublicReasonKey : null, check.AssessmentKey, until, active);
    }

    /// <summary>
    /// 只有玩家明确答应时才传 AcceptTask。自动重复的每次尝试也走本入口。
    /// settle 只用于立即结案。order 可为每个预约指定同刻序号，省略时按预约顺序追加。
    /// </summary>
    public DecisionResult Start(DecisionKey key, string instanceId, DecisionStart source,
        Func<DecisionNode, DecisionOutcome>? settle = null, Func<DecisionNode, int>? order = null)
    {
        var view = Inspect(key, out string actorId);
        if (view is null)
            return new(Unavailable, []);
        if (view.Block != None)
            return new(view.Block, []);
        if (string.IsNullOrWhiteSpace(instanceId) || _state.Instances.ContainsKey(instanceId))
            return new(InvalidInstance, []);
        bool allowed = source switch
        {
            DecisionStart.AcceptTask => view.Kind == DecisionKind.Deadline,
            DecisionStart.Manual => view.Kind != DecisionKind.Deadline,
            DecisionStart.Automatic => view.AllowAutomatic,
            _ => false
        };
        if (!allowed)
            return new(InvalidStart, []);

        var definition = _state.Definitions[key.DefinitionId];
        var progress = new DecisionProgress(key, instanceId, actorId, Now, checked(Now + view.DurationMinutes))
        {
            CooldownUntil = definition.Cooldown is { FromStart: true } rule ? checked(Now + rule.Minutes) : null
        };
        var next = _state with { Latest = _state.Latest.SetItem(key, instanceId) };
        if (view.DurationMinutes == 0)
        {
            var start = new DecisionChange(Started, progress, Now);
            var node = new DecisionNode(key, instanceId, null, Now);
            var result = Resolve(definition, node, settle);
            var done = Commit(next, Complete(progress, definition, Now, result), Finished);
            return new(None, [start, done]);
        }

        var scheduled = Schedule(next, definition, progress, order);
        return new(None, [Commit(scheduled, progress, Started)]);
    }

    public DecisionResult HandOff(string instanceId, string fromId, string toId, bool authorized)
    {
        if (string.IsNullOrWhiteSpace(instanceId) || !_state.Instances.TryGetValue(instanceId, out var item) ||
            item.Outcome is not null || item.HandlerId != fromId)
            return new(Stale, []);
        if (!authorized || !_state.Definitions[item.Key.DefinitionId].AllowHandoff ||
            string.IsNullOrWhiteSpace(toId) || fromId == toId)
            return new(Denied, []);

        var changed = item with { HandlerId = toId, Handoffs = checked(item.Handoffs + 1) };
        return new(None, [Commit(_state, changed, HandedOff)]);
    }

    /// <summary>选项及其权限由整合方校验。只确认当前实例的当前阶段，不自动推进下一项。</summary>
    public DecisionResult Answer(string instanceId, string stageId, string optionId, bool authorized)
    {
        if (_state.Waiting is not { } node || node.InstanceId != instanceId || node.StageId != stageId)
            return new(Stale, []);
        if (!authorized || string.IsNullOrWhiteSpace(optionId))
            return new(Denied, []);

        var item = _state.Instances[instanceId];
        var answer = item.Stages[^1] with { AnswerId = optionId };
        item = item with { Stages = item.Stages.SetItem(item.Stages.Length - 1, answer) };
        var timeline = new EventTimeline(_state.Timeline);
        string eventId = timeline.Snapshot.WaitingForChoice!.InstanceId;
        if (!timeline.TryConfirmChoice(eventId))
            throw new InvalidOperationException($"Timeline is not waiting for '{eventId}'.");
        var next = _state with { Timeline = timeline.Snapshot, Nodes = _state.Nodes.Remove(eventId) };
        return new(None, [Commit(next, item, Answered)]);
    }

    /// <summary>仅供模拟端在已判定提前达标或终止时调用。玩家没有取消指令。</summary>
    public DecisionResult FinishEarly(string instanceId, DecisionOutcome outcome)
    {
        if (string.IsNullOrWhiteSpace(instanceId) || !_state.Instances.TryGetValue(instanceId, out var item) ||
            item.Outcome is not null || Now >= item.DueAt)
            return new(Stale, []);
        if (_state.Waiting is not null)
            return new(Waiting, []);

        var done = Complete(item, _state.Definitions[item.Key.DefinitionId], Now, outcome);
        // 仅撤下本实例未来的预约。保留原游标、已用 ID 和其他实例的同刻序号。
        var retired = _state.Nodes.Where(pair => pair.Value.InstanceId == instanceId)
            .Select(pair => pair.Key).ToHashSet(StringComparer.Ordinal);
        var timeline = _state.Timeline with
        {
            Queue = _state.Timeline.Queue.RemoveAll(e => retired.Contains(e.InstanceId))
        };
        var next = _state with { Timeline = timeline, Nodes = _state.Nodes.RemoveRange(retired) };
        return new(None, [Commit(next, done, Finished)]);
    }

    /// <summary>单步发出一个节点。只有定义留空的判定才调用对应函数，等待答复时不发出新节点。</summary>
    public DecisionChange? AdvanceNext(Func<DecisionNode, bool>? needsChoice = null,
        Func<DecisionNode, DecisionOutcome>? settle = null)
    {
        if (_state.Next is not { } node)
            return null;
        var definition = _state.Definitions[node.Key.DefinitionId];
        var item = _state.Instances[node.InstanceId];
        var timeline = new EventTimeline(_state.Timeline);
        var current = timeline.AdvanceNext()!;
        var remaining = _state.Nodes.Remove(current.InstanceId);
        if (node.StageId is null)
        {
            var outcome = Resolve(definition, node, settle);
            var done = Complete(item, definition, node.Minute, outcome);
            return Commit(_state with { Timeline = timeline.Snapshot, Nodes = remaining }, done, Finished);
        }

        var stage = definition.Stages[item.Stages.Length];
        bool wait = stage.RequiresChoice ?? needsChoice?.Invoke(node)
            ?? throw new InvalidOperationException($"Missing event decision for '{node.InstanceId}/{node.StageId}'.");
        if (!wait && current.RequiresChoice && !timeline.TryConfirmChoice(current.InstanceId))
            throw new InvalidOperationException($"Timeline is not waiting for '{current.InstanceId}'.");
        var visit = new DecisionStageRecord(node.StageId, node.Minute, wait);
        var next = _state with { Timeline = timeline.Snapshot, Nodes = wait ? _state.Nodes : remaining };
        return Commit(next, item with { Stages = item.Stages.Add(visit) }, Stage);
    }

    /// <summary>快进含目标分钟，遇到待答事件停下。中途判定失败时不提交本次快进中的任何步骤。</summary>
    public ImmutableArray<DecisionChange> AdvanceTo(long targetMinute, Func<DecisionNode, bool>? needsChoice = null,
        Func<DecisionNode, DecisionOutcome>? settle = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(targetMinute, Now);
        var candidate = Restore(_state, _check);
        var changes = ImmutableArray.CreateBuilder<DecisionChange>();
        while (candidate._state.Next is { } node && node.Minute <= targetMinute)
            changes.Add(candidate.AdvanceNext(needsChoice, settle)!);
        if (candidate.Now < targetMinute && candidate._state.Waiting is null)
        {
            var timeline = new EventTimeline(candidate._state.Timeline);
            timeline.AdvanceTo(targetMinute);
            candidate._state = candidate._state with { Timeline = timeline.Snapshot };
        }
        _state = candidate._state;
        return changes.ToImmutable();
    }

    private static DecisionSnapshot Schedule(DecisionSnapshot state, DecisionDefinition definition,
        DecisionProgress item, Func<DecisionNode, int>? order)
    {
        var timeline = new EventTimeline(state.Timeline);
        var nodes = state.Nodes.ToBuilder();
        TimelineEvent? previous = null;
        int index = 0;
        foreach (var stage in definition.Stages)
            Add(stage.Id, checked(item.StartedAt + stage.OffsetMinutes), stage.RequiresChoice != false);
        Add(null, item.DueAt, false);
        return state with { Timeline = timeline.Snapshot, Nodes = nodes.ToImmutable() };

        void Add(string? stageId, long due, bool mayWait)
        {
            var node = new DecisionNode(item.Key, item.InstanceId, stageId, due);
            int position = order?.Invoke(node) ?? AppendOrder(timeline.Snapshot, due);
            if (previous?.DueMinute == due && position <= previous.Order)
                throw new ArgumentException("Same-minute stages must remain in definition order.", nameof(order));

            // 条件事件先预约停点，实际判为普通事件时在同一步确认。
            string eventId = FormattableString.Invariant($"{index++}:{item.InstanceId}");
            previous = new TimelineEvent(eventId, due, position, mayWait);
            timeline.Schedule(previous);
            nodes.Add(eventId, node);
        }
    }

    private static int AppendOrder(TimelineSnapshot cursor, long due)
    {
        int? last = cursor.PendingEvents.LastOrDefault(e => e.DueMinute == due)?.Order
            ?? (due == cursor.CurrentMinute ? cursor.LastOrder : null);
        return checked((last ?? -1) + 1);
    }

    private static DecisionOutcome Resolve(DecisionDefinition definition, DecisionNode node,
        Func<DecisionNode, DecisionOutcome>? settle) =>
        definition.Outcome ?? settle?.Invoke(node)
        ?? throw new InvalidOperationException($"Missing outcome for '{node.InstanceId}'.");

    private static DecisionProgress Complete(DecisionProgress item, DecisionDefinition definition, long minute,
        DecisionOutcome outcome)
    {
        if (!Enum.IsDefined(outcome))
            throw new ArgumentOutOfRangeException(nameof(outcome));
        long? until = null;
        if (definition.Cooldown is { } rule)
        {
            long duration = outcome == DecisionOutcome.Failure ? rule.FailureMinutes ?? rule.Minutes : rule.Minutes;
            until = checked((rule.FromStart ? item.StartedAt : minute) + duration);
        }
        return item with { Outcome = outcome, CompletedAt = minute, CooldownUntil = until };
    }

    private DecisionChange Commit(DecisionSnapshot next, DecisionProgress progress, DecisionChangeKind kind)
    {
        _state = next with { Instances = next.Instances.SetItem(progress.InstanceId, progress) };
        return new(kind, progress, Now);
    }
}
