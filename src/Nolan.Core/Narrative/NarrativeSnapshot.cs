using System.Collections.Immutable;

namespace Nolan.Core.Narrative;

public sealed record PendingChoice(string DefinitionId, string InstanceId);

public sealed record ResolvedChoice(string DefinitionId, string OptionId);

/// <summary>Immutable simulation state for a single chapter. Never pass this to a player view.</summary>
public sealed record NarrativeSnapshot
{
    public string ChapterId { get; }
    public string CharacterId { get; }
    public ImmutableDictionary<string, int> Metrics { get; internal init; }
    public PendingChoice? Pending { get; internal init; }
    public ImmutableDictionary<string, ResolvedChoice> ResolvedByInstance { get; internal init; }
        = ImmutableDictionary<string, ResolvedChoice>.Empty;
    public ImmutableHashSet<string> KnownMaterialIds { get; internal init; } = ImmutableHashSet<string>.Empty;

    // In-memory checkpoints share read-only definitions. Progress above only references IDs.
    internal ImmutableDictionary<string, ChoiceDefinition> Choices { get; }
    internal ImmutableDictionary<string, NarrativeMaterial> Materials { get; }

    internal NarrativeSnapshot(
        string chapterId,
        string characterId,
        IReadOnlyDictionary<string, int> metrics,
        IEnumerable<ChoiceDefinition> choices,
        IEnumerable<NarrativeMaterial> materials)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(chapterId);
        ArgumentException.ThrowIfNullOrWhiteSpace(characterId);
        ChapterId = chapterId;
        CharacterId = characterId;
        Metrics = metrics.ToImmutableDictionary(StringComparer.Ordinal);
        Choices = choices.ToImmutableDictionary(choice => choice.DefinitionId, StringComparer.Ordinal);
        Materials = materials.ToImmutableDictionary(material => material.Id, StringComparer.Ordinal);

        foreach (string id in Metrics.Keys.Concat(Choices.Keys).Concat(Materials.Keys))
            ArgumentException.ThrowIfNullOrWhiteSpace(id);

        foreach (var choice in Choices.Values)
        {
            if (choice.Options.IsDefault)
                throw new ArgumentException($"Missing options for '{choice.DefinitionId}'.", nameof(choices));

            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var option in choice.Options)
            {
                if (option is null || string.IsNullOrWhiteSpace(option.Id) || !ids.Add(option.Id))
                    throw new ArgumentException($"Invalid or duplicate option ID in '{choice.DefinitionId}'.", nameof(choices));
                if (option.Effects.IsDefault || option.Effects.Any(effect => string.IsNullOrWhiteSpace(effect.MetricId)))
                    throw new ArgumentException($"Invalid effects in '{choice.DefinitionId}/{option.Id}'.", nameof(choices));
            }
        }
    }
}
