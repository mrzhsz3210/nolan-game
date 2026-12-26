using System.Collections.Immutable;

namespace Nolan.Core.Statuses;

/// <summary>单写入者。在当前分钟依调用顺序执行，需共同裁决的施加使用 ApplyBatch。</summary>
public sealed class StatusSession
{
    private StatusSnapshot _state;
    private StatusRules Rules => _state.Rules;

    public StatusSession(IEnumerable<StatusDefinition> definitions, long initialMinute = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(initialMinute);
        _state = new StatusSnapshot(new StatusRules(definitions), initialMinute);
    }

    private StatusSession(StatusSnapshot snapshot) => _state = snapshot;

    public long CurrentMinute => _state.CurrentMinute;
    public long? NextChangeMinute => _state.Sources.Values.Min(x => x.StageEndsAt);
    public StatusSnapshot Capture() => _state;
    public static StatusSession Restore(StatusSnapshot snapshot) =>
        new(snapshot ?? throw new ArgumentNullException(nameof(snapshot)));

    /// <summary>同键重新给出完整阶段计划。当前阶段 ID 不变时仅刷新，不重复首次通知。</summary>
    public ImmutableArray<StatusChange> Apply(StatusGrant grant) => ApplyBatch([grant]);

    /// <summary>先校验整批并按对象裁定替换，淘汰的申请不产生取得通知，也不占用首次标记。</summary>
    public ImmutableArray<StatusChange> ApplyBatch(IEnumerable<StatusGrant> grants)
    {
        ArgumentNullException.ThrowIfNull(grants);
        var pending = new Dictionary<StatusKey, StatusGrant>();
        foreach (var grant in grants)
        {
            Rules.Validate(grant, CurrentMinute);
            pending.Add(grant.Key, grant);
        }

        if (pending.Count == 0)
            return [];

        var byTarget = _state.Sources.Keys.ToLookup(k => k.TargetId, StringComparer.Ordinal);
        var sources = _state.Sources.ToBuilder();
        var acquired = _state.Acquired.ToBuilder();
        List<StatusChange> changes = [];
        foreach (var group in pending.Keys.GroupBy(k => k.TargetId))
        {
            var existing = byTarget[group.Key];
            var replaced = Rules.Blocked(existing.Concat(group).Select(k => k.StatusId), replacing: true);
            foreach (var key in existing.Where(k => replaced.Contains(k.StatusId)))
            {
                changes.Add(new(CurrentMinute, key, StatusChangeKind.Replaced, sources[key].Stage.Id));
                sources.Remove(key);
            }

            foreach (var key in group)
            {
                if (replaced.Contains(key.StatusId))
                    continue;
                var grant = pending[key];
                var source = StatusSource.Start(grant, 0, CurrentMinute);
                if (sources.TryGetValue(key, out var previous))
                {
                    if (previous.Stage.Id != source.Stage.Id)
                        changes.Add(new(CurrentMinute, key, StatusChangeKind.StageChanged,
                            source.Stage.Id, previous.Stage.Id));
                }
                else
                {
                    bool first = acquired.Add(key);
                    if (!grant.Preexisting)
                        changes.Add(new(CurrentMinute, key, StatusChangeKind.Acquired,
                            source.Stage.Id, IsFirstAcquisition: first));
                }
                sources[key] = source;
            }
        }

        return Commit(_state with { Sources = sources.ToImmutable(), Acquired = acquired.ToImmutable() }, changes);
    }

    public ImmutableArray<StatusChange> Remove(StatusKey key)
    {
        key.Validate();
        if (!_state.Sources.TryGetValue(key, out var source))
            return [];
        _state = _state with { Sources = _state.Sources.Remove(key) };
        return [new(CurrentMinute, key, StatusChangeKind.Removed, source.Stage.Id)];
    }

    /// <summary>含目标分钟。所有来源各走自己的阶段时间，包含被压制或暂未计入的来源。</summary>
    /// <remarks>若通知会触发其他动作，调用方可按 NextChangeMinute 分段推进，在每个边界消费通知。</remarks>
    public ImmutableArray<StatusChange> AdvanceTo(long targetMinute)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(targetMinute, CurrentMinute);
        if (targetMinute == CurrentMinute)
            return [];

        var sources = _state.Sources.ToBuilder();
        List<StatusChange> changes = [];
        foreach (var (key, initial) in _state.Sources)
        {
            var current = initial;
            while (current.StageEndsAt is long end && end <= targetMinute)
            {
                string previous = current.Stage.Id;
                int next = current.StageIndex + 1;
                if (next == current.Grant.Stages.Length)
                {
                    sources.Remove(key);
                    changes.Add(new(end, key, StatusChangeKind.Expired, previous));
                    break;
                }
                current = StatusSource.Start(current.Grant, next, end);
                sources[key] = current;
                changes.Add(new(end, key, StatusChangeKind.StageChanged, current.Stage.Id, previous));
            }
        }
        return Commit(_state with { CurrentMinute = targetMinute, Sources = sources.ToImmutable() }, changes);
    }

    private ImmutableArray<StatusChange> Commit(StatusSnapshot next, List<StatusChange> changes)
    {
        var ordered = changes.OrderBy(e => e.Minute)
            .ThenByDescending(e => e.Kind == StatusChangeKind.Replaced)
            .ThenByDescending(e => Rules.ById[e.Key.StatusId].Priority)
            .ThenBy(e => e.Key.TargetId, StringComparer.Ordinal)
            .ThenBy(e => e.Key.StatusId, StringComparer.Ordinal)
            .ThenBy(e => e.Key.SourceId, StringComparer.Ordinal)
            .ToImmutableArray();
        _state = next;
        return ordered;
    }

    /// <summary>只返回生效中的公开效果，不公开内部标志、候选来源或未来阶段。</summary>
    public ImmutableArray<StatusEffect> Query(string targetId) =>
        [.. EffectiveSources(targetId).Where(s => Rules.ById[s.Key.StatusId].IsPublic).Select(s => s.Effect)];

    /// <summary>决议和模拟用。先解决压制，再按每项状态的来源强度和 ID 选择贡献。</summary>
    public ImmutableArray<EffectiveStatus> EffectiveSources(string targetId, string? statusId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetId);
        if (statusId != null)
            ArgumentException.ThrowIfNullOrWhiteSpace(statusId);

        var groups = _state.Sources.Values.Where(x => x.Grant.Key.TargetId == targetId)
            .GroupBy(x => x.Grant.Key.StatusId).OrderBy(g => g.Key, StringComparer.Ordinal).ToArray();
        var suppressed = Rules.Blocked(groups.Select(g => g.Key), replacing: false);
        var result = ImmutableArray.CreateBuilder<EffectiveStatus>();
        foreach (var group in groups)
        {
            if (suppressed.Contains(group.Key) || (statusId != null && group.Key != statusId))
                continue;
            var rule = Rules.ById[group.Key];
            int rank = 0;
            foreach (var source in group.OrderByDescending(x => x.Stage.Strength)
                .ThenBy(x => x.Grant.Key.SourceId, StringComparer.Ordinal))
            {
                if ((rule.Stacking == StatusStacking.Strongest && rank > 0) ||
                    (rule.Stacking == StatusStacking.Weighted && rank >= rule.RankWeights.Length))
                    break;
                decimal weight = rule.Stacking == StatusStacking.Weighted ? rule.RankWeights[rank] : 1m;
                result.Add(Project(rule, source, weight));
                rank++;
            }
        }
        return result.ToImmutable();
    }

    private static EffectiveStatus Project(StatusDefinition rule, StatusSource source, decimal weight)
    {
        var key = source.Grant.Key;
        var origin = source.Grant.PublicSourceId ?? key.SourceId;
        var stage = source.Stage;
        var contributions = stage.Modifiers.Select(modifier =>
        {
            // 对直接乘数只折算相对 1 的变化，平加和比例从 0 算起。
            decimal neutral = modifier.Kind == ModifierKind.Factor ? 1m : 0m;
            decimal amount = weight == 1m ? modifier.Value : neutral + (modifier.Value - neutral) * weight;
            return new ModifierContribution(origin, modifier with { Value = amount }, key.StatusId, key.TargetId);
        }).ToImmutableArray();
        var effect = new StatusEffect(key.TargetId, key.StatusId, rule.CategoryId, origin,
            stage.Id, source.StageEndsAt, contributions);
        return new EffectiveStatus(key, stage.Flags, effect);
    }
}
