using System.Collections.Immutable;

namespace Nolan.Core.Narrative;

// Definitions are supplied for the active chapter. Presence describes the scene only.
public sealed record ChoiceDefinition(
    string DefinitionId,
    bool CharacterPresent,
    bool OpenToPlayer,
    ImmutableArray<ChoiceOption> Options);

public sealed record ChoiceOption(string Id, bool Visible, ImmutableArray<MetricDelta> Effects);

public readonly record struct MetricDelta(string MetricId, int Delta);

public sealed record NarrativeMaterial(string Id, string Title, string Text);

public enum ChoiceResult
{
    Accepted,
    UnknownDefinition,
    NotAllowed,
    InvalidInstance,
    AlreadyPending,
    StaleInstance,
    AlreadyResolved,
    InvalidOption,
    MissingMetric,
    MetricOverflow
}

// Only these projections go to the player. Option IDs are in definition order.
public sealed record ChoicePrompt(
    string DefinitionId,
    string InstanceId,
    bool CharacterPresent,
    ImmutableArray<string> OptionIds);

public sealed record NarrativeView(
    string ChapterId,
    string CharacterId,
    ChoicePrompt? Pending,
    ImmutableDictionary<string, NarrativeMaterial> Materials);
