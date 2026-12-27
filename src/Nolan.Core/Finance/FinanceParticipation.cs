namespace Nolan.Core.Finance;

public enum FinanceMode { Managed = 0, Guided = 1, Manual = 2 }
public enum FinanceOrigin { Market, ScriptedFocus, RequiredStory }
public enum FinanceSeverity { Routine, Minor, Moderate, Major }
public enum FinanceResponse { Background, Optional, PolicyChoice, Takeover }

/// <summary>
/// 存档分支的不可变选择。上层保留原危机实例、已付费用与已作出的选择。
/// 改档只重判剩余事务的办理方式，不创建第二场危机。
/// </summary>
public sealed record FinanceParticipation
{
    public static FinanceParticipation Unopened { get; } = new(mode: null);

    public FinanceMode? Mode { get; }

    private FinanceParticipation(FinanceMode? mode) => Mode = mode;

    public FinanceParticipation Select(FinanceMode requested)
    {
        if (!Enum.IsDefined(requested))
            throw new ArgumentOutOfRangeException(nameof(requested));
        if (Mode is { } current && requested > current)
            throw new InvalidOperationException("Finance management cannot be upgraded in this branch.");
        return requested == Mode ? this : new(requested);
    }

    /// <summary>只判定金融事件的参与方式。真实供应冲击和多场危机的优先顺序由上层另算。</summary>
    public FinanceResponse RespondTo(FinanceOrigin origin, FinanceSeverity severity, bool nationalPolicy = false)
    {
        if (!Enum.IsDefined(origin))
            throw new ArgumentOutOfRangeException(nameof(origin));
        if (!Enum.IsDefined(severity))
            throw new ArgumentOutOfRangeException(nameof(severity));

        if (origin == FinanceOrigin.RequiredStory)
            return FinanceResponse.Takeover;
        if (origin == FinanceOrigin.ScriptedFocus)
            return severity == FinanceSeverity.Major ? FinanceResponse.Takeover : FinanceResponse.PolicyChoice;

        return (Mode, severity) switch
        {
            (null or FinanceMode.Managed, _) => FinanceResponse.Background,
            (_, FinanceSeverity.Major) => FinanceResponse.Takeover,
            (FinanceMode.Guided, FinanceSeverity.Moderate) when nationalPolicy => FinanceResponse.PolicyChoice,
            (FinanceMode.Manual, FinanceSeverity.Minor or FinanceSeverity.Moderate) => FinanceResponse.Optional,
            _ => FinanceResponse.Background
        };
    }
}
