using System.Collections.Immutable;

namespace Nolan.Core.Statuses;

internal sealed class StatusRules
{
    internal ImmutableDictionary<string, StatusDefinition> ById { get; }
    private readonly ImmutableArray<StatusDefinition> _order;

    internal StatusRules(IEnumerable<StatusDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        var rules = definitions.ToArray();
        foreach (var rule in rules)
        {
            ArgumentNullException.ThrowIfNull(rule);
            ArgumentException.ThrowIfNullOrWhiteSpace(rule.Id);
            ArgumentException.ThrowIfNullOrWhiteSpace(rule.CategoryId);
            bool hasWeights = !rule.RankWeights.IsDefaultOrEmpty;
            if (!Enum.IsDefined(rule.Stacking) || rule.RankWeights.IsDefault ||
                hasWeights != (rule.Stacking == StatusStacking.Weighted) ||
                rule.RankWeights.Any(weight => weight is <= 0 or > 1))
                throw new ArgumentException($"Invalid merge rule for '{rule.Id}'.", nameof(definitions));
        }

        ById = rules.ToImmutableDictionary(x => x.Id, StringComparer.Ordinal);
        _order = ConflictOrder(rules.OrderByDescending(x => x.Priority)
            .ThenBy(x => x.Id, StringComparer.Ordinal).ToArray());
    }

    // 单向规则先处理施加方。双向冲突取高优先级，同级取序号较小的 ID。
    // 剩余依赖必须无环，防止压制链依赖容器的枚举顺序。
    private ImmutableArray<StatusDefinition> ConflictOrder(StatusDefinition[] ranked)
    {
        var links = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var rule in ranked)
        {
            if (rule.Replaces.IsDefault || rule.Suppresses.IsDefault)
                throw new ArgumentException($"Missing conflict list for '{rule.Id}'.");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var id in rule.Replaces.Concat(rule.Suppresses))
                if (id == null || id == rule.Id || !ById.ContainsKey(id) || !ids.Add(id))
                    throw new ArgumentException($"Invalid conflict '{rule.Id}' -> '{id}'.");
            links.Add(rule.Id, ids);
        }

        var incoming = ranked.ToDictionary(x => x.Id, _ => 0, StringComparer.Ordinal);
        foreach (var rule in ranked)
        {
            foreach (var id in links[rule.Id])
            {
                links[id].Remove(rule.Id);
                incoming[id]++;
            }
        }

        var ordered = ImmutableArray.CreateBuilder<StatusDefinition>();
        foreach (var rule in ranked)
            if (incoming[rule.Id] == 0)
                ordered.Add(rule);
        for (int i = 0; i < ordered.Count; i++)
            foreach (var id in links[ordered[i].Id].Order(StringComparer.Ordinal))
                if (--incoming[id] == 0)
                    ordered.Add(ById[id]);

        if (ordered.Count != ranked.Length)
            throw new ArgumentException("Cyclic status conflicts.");
        return ordered.ToImmutable();
    }

    internal HashSet<string> Blocked(IEnumerable<string> ids, bool replacing)
    {
        var remaining = ids.ToHashSet(StringComparer.Ordinal);
        var blocked = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rule in _order)
        {
            if (remaining.Count == 0)
                break;
            // 只向排序靠后的条目施加冲突，防止落选的反向替换绕过优先级。
            if (!remaining.Remove(rule.Id) || blocked.Contains(rule.Id))
                continue;
            var targets = replacing ? rule.Replaces : rule.Suppresses;
            foreach (var id in targets)
                if (remaining.Contains(id))
                    blocked.Add(id);
        }
        return blocked;
    }

    internal void Validate(StatusGrant grant, long minute)
    {
        ArgumentNullException.ThrowIfNull(grant);
        grant.Key.Validate();
        if (grant.PublicSourceId != null)
            ArgumentException.ThrowIfNullOrWhiteSpace(grant.PublicSourceId);
        if (!ById.ContainsKey(grant.Key.StatusId) || grant.Stages.IsDefaultOrEmpty)
            throw new ArgumentException($"Unknown status or missing stages for '{grant.Key}'.", nameof(grant));

        // 连后续阶段也在首次提交前检查，快进时不留下无法表示的到期分钟。
        for (int i = 0; i < grant.Stages.Length; i++)
        {
            var stage = grant.Stages[i];
            ArgumentNullException.ThrowIfNull(stage);
            ArgumentException.ThrowIfNullOrWhiteSpace(stage.Id);
            if (stage.DurationMinutes is long duration)
            {
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(duration);
                minute = checked(minute + duration);
            }
            else if (i + 1 < grant.Stages.Length)
                throw new ArgumentException("A permanent stage must be last.", nameof(grant));

            if (stage.Modifiers.IsDefault || stage.Flags.IsDefault || stage.Flags.Any(string.IsNullOrWhiteSpace)
                || stage.Flags.Distinct(StringComparer.Ordinal).Count() != stage.Flags.Length)
                throw new ArgumentException($"Invalid effects for '{stage.Id}'.", nameof(grant));
            foreach (var modifier in stage.Modifiers)
                modifier.Validate();
        }
    }
}
