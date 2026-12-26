using Nolan.Core.Narrative;
using Nolan.Core.Timeline;

namespace Nolan.Core.Simulation;

/// <summary>角色界面只能查询可见信息和提交具体选项。</summary>
public interface IPlayerChoices
{
    NarrativeView Query();
    ChoiceResult Choose(string definitionId, string instanceId, string optionId);
}

/// <summary>单写入者。所有跨模块的操作都在独立副本上完成，再一起更新检查点。</summary>
public sealed class SimulationSession : IPlayerChoices
{
    private SimulationSnapshot _state;

    public SimulationSession(
        string chapterId,
        string characterId,
        IReadOnlyDictionary<string, int> metrics,
        IEnumerable<ChoiceDefinition> choices,
        IEnumerable<NarrativeMaterial> materials,
        long initialMinute = 0)
    {
        var timeline = new EventTimeline(initialMinute);
        var narrative = new NarrativeSession(chapterId, characterId, metrics, choices, materials);
        _state = new SimulationSnapshot(timeline.Snapshot, narrative.Capture());
    }

    private SimulationSession(SimulationSnapshot snapshot) => _state = snapshot;

    public SimulationSnapshot Capture() => _state;

    public static SimulationSession Restore(SimulationSnapshot snapshot) =>
        new(snapshot ?? throw new ArgumentNullException(nameof(snapshot)));

    public NarrativeView Query() => NarrativeSession.Restore(_state.Narrative).Query();

    /// <summary>从当前分钟起预约普通任务，同刻次序由调用方给出。</summary>
    public void Schedule(string instanceId, long delayMinutes, int order) =>
        _state = _state with { Timeline = Schedule(instanceId, delayMinutes, order, requiresChoice: false) };

    public ChoiceResult ScheduleChoice(string definitionId, string instanceId, long delayMinutes, int order)
    {
        // 仅在副本上试开未来的事件，保留本局正在等待的选择。
        var preview = NarrativeSession.Restore(_state.Narrative with { Pending = null });
        var result = preview.Offer(definitionId, instanceId);
        if (result != ChoiceResult.Accepted)
            return result;

        _state = _state with
        {
            Timeline = Schedule(instanceId, delayMinutes, order, requiresChoice: true),
            ScheduledChoices = _state.ScheduledChoices.Add(instanceId, definitionId)
        };
        return result;
    }

    private TimelineSnapshot Schedule(string instanceId, long delayMinutes, int order, bool requiresChoice)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(delayMinutes);
        var timeline = new EventTimeline(_state.Timeline);
        long due = checked(_state.Timeline.CurrentMinute + delayMinutes);
        timeline.Schedule(new TimelineEvent(instanceId, due, order, requiresChoice));
        return timeline.Snapshot;
    }

    /// <summary>推进至目标分钟（含），只返回本次新发出的事件。</summary>
    public IReadOnlyList<TimelineEvent> AdvanceTo(long targetMinute)
    {
        var timeline = new EventTimeline(_state.Timeline);
        var emitted = timeline.AdvanceTo(targetMinute);
        CommitAdvance(timeline.Snapshot);
        return emitted;
    }

    /// <summary>只发出下一项，等待选择或队列为空时返回 null。</summary>
    public TimelineEvent? AdvanceNext()
    {
        var timeline = new EventTimeline(_state.Timeline);
        var item = timeline.AdvanceNext();
        CommitAdvance(timeline.Snapshot);
        return item;
    }

    private void CommitAdvance(TimelineSnapshot timeline)
    {
        if (timeline == _state.Timeline)
            return;
        if (timeline.WaitingForChoice is not { } waiting)
        {
            _state = _state with { Timeline = timeline };
            return;
        }

        string id = waiting.InstanceId;
        string definitionId = _state.ScheduledChoices[id];
        var narrative = NarrativeSession.Restore(_state.Narrative);
        var result = narrative.Offer(definitionId, id);
        if (result != ChoiceResult.Accepted)
            throw new InvalidOperationException($"Cannot open scheduled choice '{id}': {result}.");

        // 指标到期前可能改变。在独立副本上确认至少一项能结算，避免进入无法解除的等待。
        var pending = narrative.Capture();
        var trial = NarrativeSession.Restore(pending);
        var options = trial.Query().Pending!.OptionIds;
        if (!options.Any(option => trial.Choose(definitionId, id, option) == ChoiceResult.Accepted))
            throw new InvalidOperationException($"No visible option can be settled for '{id}' at minute {timeline.CurrentMinute}.");

        _state = _state with
        {
            Timeline = timeline,
            Narrative = pending,
            ScheduledChoices = _state.ScheduledChoices.Remove(id)
        };
    }

    public ChoiceResult Choose(string definitionId, string instanceId, string optionId)
    {
        var narrative = NarrativeSession.Restore(_state.Narrative);
        var result = narrative.Choose(definitionId, instanceId, optionId);
        if (result != ChoiceResult.Accepted)
            return result;

        var timeline = new EventTimeline(_state.Timeline);
        if (!timeline.TryConfirmChoice(instanceId))
            throw new InvalidOperationException($"Timeline is not waiting for '{instanceId}'.");

        _state = _state with { Timeline = timeline.Snapshot, Narrative = narrative.Capture() };
        return result;
    }

    public bool Receive(string recipientId, string materialId) =>
        UpdateMaterials(narrative => narrative.Receive(recipientId, materialId));

    public bool Publish(string materialId) =>
        UpdateMaterials(narrative => narrative.Publish(materialId));

    private bool UpdateMaterials(Func<NarrativeSession, bool> update)
    {
        var narrative = NarrativeSession.Restore(_state.Narrative);
        if (!update(narrative))
            return false;

        _state = _state with { Narrative = narrative.Capture() };
        return true;
    }
}
