using System.Collections.Immutable;

namespace Nolan.Core.Narrative;

/// <summary>Single-writer simulation API. Only Query() and Choose() are player-facing operations.</summary>
public sealed class NarrativeSession
{
    private NarrativeSnapshot _state;

    public NarrativeSession(
        string chapterId,
        string characterId,
        IReadOnlyDictionary<string, int> metrics,
        IEnumerable<ChoiceDefinition> choices,
        IEnumerable<NarrativeMaterial> materials)
        : this(new NarrativeSnapshot(chapterId, characterId, metrics, choices, materials)) { }

    private NarrativeSession(NarrativeSnapshot state) => _state = state;

    public NarrativeSnapshot Capture() => _state;

    public static NarrativeSession Restore(NarrativeSnapshot snapshot) =>
        new(snapshot ?? throw new ArgumentNullException(nameof(snapshot)));

    // Only a choice open to this chapter's player can become pending.
    public ChoiceResult Offer(string definitionId, string instanceId)
    {
        if (string.IsNullOrWhiteSpace(instanceId))
            return ChoiceResult.InvalidInstance;
        if (_state.ResolvedByInstance.ContainsKey(instanceId))
            return ChoiceResult.AlreadyResolved;
        if (_state.Pending is not null)
            return ChoiceResult.AlreadyPending;
        if (string.IsNullOrWhiteSpace(definitionId) || !_state.Choices.TryGetValue(definitionId, out var choice))
            return ChoiceResult.UnknownDefinition;
        if (!choice.OpenToPlayer || !choice.Options.Any(option => option.Visible))
            return ChoiceResult.NotAllowed;

        _state = _state with { Pending = new PendingChoice(definitionId, instanceId) };
        return ChoiceResult.Accepted;
    }

    public NarrativeView Query()
    {
        ChoicePrompt? prompt = null;
        if (_state.Pending is { } pending)
        {
            var choice = _state.Choices[pending.DefinitionId];
            prompt = new ChoicePrompt(pending.DefinitionId, pending.InstanceId, choice.CharacterPresent,
                [.. choice.Options.Where(option => option.Visible).Select(option => option.Id)]);
        }

        var known = _state.KnownMaterialIds.ToImmutableDictionary(id => id, id => _state.Materials[id]);
        return new NarrativeView(_state.ChapterId, _state.CharacterId, prompt, known);
    }

    public ChoiceResult Choose(string definitionId, string instanceId, string optionId)
    {
        if (string.IsNullOrWhiteSpace(instanceId))
            return ChoiceResult.InvalidInstance;
        if (_state.ResolvedByInstance.ContainsKey(instanceId))
            return ChoiceResult.AlreadyResolved;
        if (_state.Pending is not { } pending ||
            pending.InstanceId != instanceId || pending.DefinitionId != definitionId)
            return ChoiceResult.StaleInstance;

        var choice = _state.Choices[definitionId];
        var option = choice.Options.FirstOrDefault(item => item.Visible && item.Id == optionId);
        if (option is null)
            return ChoiceResult.InvalidOption;

        // Apply deltas in declaration order to a private candidate, including repeated targets.
        var metrics = _state.Metrics.ToBuilder();
        foreach (var effect in option.Effects)
        {
            if (!metrics.TryGetValue(effect.MetricId, out int value))
                return ChoiceResult.MissingMetric;
            long next = (long)value + effect.Delta;
            if (next is < int.MinValue or > int.MaxValue)
                return ChoiceResult.MetricOverflow;
            metrics[effect.MetricId] = (int)next;
        }

        _state = _state with
        {
            Metrics = metrics.ToImmutable(),
            Pending = null,
            ResolvedByInstance = _state.ResolvedByInstance.Add(instanceId, new ResolvedChoice(definitionId, optionId))
        };
        return ChoiceResult.Accepted;
    }

    // Only the simulation can publish a material or deliver it to this character.
    public bool Publish(string materialId) => Learn(materialId);

    public bool Receive(string recipientId, string materialId) =>
        recipientId == _state.CharacterId && Learn(materialId);

    private bool Learn(string materialId)
    {
        if (string.IsNullOrWhiteSpace(materialId) || !_state.Materials.ContainsKey(materialId) ||
            _state.KnownMaterialIds.Contains(materialId))
            return false;

        _state = _state with { KnownMaterialIds = _state.KnownMaterialIds.Add(materialId) };
        return true;
    }
}
