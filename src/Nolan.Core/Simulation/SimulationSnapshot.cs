using System.Collections.Immutable;
using Nolan.Core.Narrative;
using Nolan.Core.Timeline;

namespace Nolan.Core.Simulation;

/// <summary>完整的内存检查点。仅供模拟恢复和开发诊断，角色界面使用 NarrativeView。</summary>
public sealed record SimulationSnapshot
{
    internal SimulationSnapshot(TimelineSnapshot timeline, NarrativeSnapshot narrative)
    {
        Timeline = timeline;
        Narrative = narrative;
    }

    public TimelineSnapshot Timeline { get; internal init; }
    public NarrativeSnapshot Narrative { get; internal init; }

    // 尚未发出的必选事件。发出后，叙事模块的 Pending 接管这对标识。
    internal ImmutableDictionary<string, string> ScheduledChoices { get; init; }
        = ImmutableDictionary<string, string>.Empty;
}
