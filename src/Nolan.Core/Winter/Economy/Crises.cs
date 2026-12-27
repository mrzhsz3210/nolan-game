using System.Collections.Immutable;
using Nolan.Core.Finance;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Core.Winter.Economy;

public enum Hazard { Harvest, Coal, Orders, Banks, Payments, Inflation }
public enum EmergencyPhase { Clear, Warning, Local, Coordination, National, Recovering }

public sealed record Shock(string Id, Hazard Cause, int FirstMonth, int Duration, decimal Share,
    string? District = null, decimal Alternative = 0, FinanceOrigin Origin = FinanceOrigin.Market)
{
    public decimal Exposure => Delivery.Loss(Share, Alternative);
    public bool Applies(int month) => month >= FirstMonth && month - FirstMonth < Duration;
}

public readonly record struct RiskObservation(decimal LocalShare, decimal NationalShare,
    bool Warning = false, bool ActualDelay = false, bool CityDefault = false, bool BankClosure = false,
    bool SovereignDefault = false, bool ClearingFailure = false, bool Mandatory = false,
    bool GoalMet = true, bool StillActive = false, bool SignedRestructuring = false,
    bool EssentialPaymentsRestored = false);

/// <summary>严重程度按实际后果判断。接管资格另查金融来源、参与方式和同刻优先顺序。</summary>
public readonly record struct RiskHistory(EmergencyPhase Phase, int LocalMonths = 0,
    int NationalMonths = 0, int BelowThreshold = 0)
{
    // 只汇报当前最严重的后果，各地、各类损失继续在原账上计时。恢复期不能压过仍在发生的事件。
    internal RiskHistory MoreSevere(RiskHistory other)
    {
        static int Rank(EmergencyPhase phase) => phase switch
        {
            EmergencyPhase.Clear => 0,
            EmergencyPhase.Recovering => 1,
            _ => 1 + (int)phase
        };
        var highest = Rank(other.Phase) > Rank(Phase) ? other : this;
        return highest with
        {
            LocalMonths = Math.Max(LocalMonths, other.LocalMonths),
            NationalMonths = Math.Max(NationalMonths, other.NationalMonths)
        };
    }

    public RiskHistory Review(RiskObservation observation)
    {
        int local = Fraction(observation.LocalShare) >= .10m ? LocalMonths + 1 : 0;
        int national = Fraction(observation.NationalShare) >= .15m ? NationalMonths + 1 : 0;
        bool direct = observation.ClearingFailure || observation.SovereignDefault || observation.Mandatory;
        var phase = direct || national >= 2 ? EmergencyPhase.National
            : observation.CityDefault || observation.BankClosure || local >= 2 ? EmergencyPhase.Coordination
            : observation.ActualDelay || observation.LocalShare >= .05m ? EmergencyPhase.Local
            : observation.Warning ? EmergencyPhase.Warning : EmergencyPhase.Clear;
        int cool = 0;
        if (Phase is EmergencyPhase.National or EmergencyPhase.Coordination && phase < Phase)
        {
            bool below = Phase == EmergencyPhase.National ? national == 0 : local == 0;
            cool = below && !observation.StillActive ? BelowThreshold + 1 : 0;
            bool resolved = observation.SignedRestructuring && observation.EssentialPaymentsRestored;
            if (!resolved && (cool < 2 || !observation.GoalMet)) phase = Phase;
            else if (phase <= EmergencyPhase.Warning) phase = EmergencyPhase.Recovering;
        }
        return new(phase, local, national, cool);
    }
}

public readonly record struct PriceCrisis(int AccelerationMonths, bool Active)
{
    public PriceCrisis Close(decimal monthlyChange, bool refusal, bool hoarding, bool repeatedEmergencyFinancing)
    {
        int count = monthlyChange >= .20m ? AccelerationMonths + 1 : 0;
        return new(count, count >= 3 && (refusal || hoarding || repeatedEmergencyFinancing));
    }
}

public sealed record NationalEmergency(string Id, Hazard Cause, FinanceOrigin Origin, int FirstMinute,
    int? Deadline = null, bool IsFinancial = false, bool NeedsTakeover = true, bool Resolved = false)
{
    internal int Priority => Origin == FinanceOrigin.RequiredStory ? 0
        : Origin == FinanceOrigin.ScriptedFocus && Deadline != null ? 1
        : Cause is Hazard.Payments or Hazard.Harvest or Hazard.Coal ? 2 : 3;

    public bool CanTakeOver(FinanceParticipation participation) =>
        NeedsTakeover && !Resolved && (!IsFinancial ||
            participation.RespondTo(Origin, FinanceSeverity.Major) == FinanceResponse.Takeover);
}

public readonly record struct FocusTime(long Primary, long Secondary, int HalfMinute = 0);

/// <summary>单个临时槽。不受接管的危机仍保留事实、后果与已经办完的步骤。</summary>
public sealed record EmergencyQueue
{
    public FocusTime Regular { get; private init; }
    public string? Active { get; private init; }
    public ImmutableDictionary<string, long> Progress { get; private init; } = ImmutableDictionary<string, long>.Empty;
    public ImmutableArray<string> Interrupted { get; private init; } = [];

    public EmergencyQueue(FocusTime original) => Regular = original;

    public EmergencyQueue Select(IEnumerable<NationalEmergency> pending, FinanceParticipation mode,
        bool politicalEnding = false)
    {
        if (politicalEnding) return this with { Active = null, Interrupted = [] };
        var eligible = pending.Where(item => item.CanTakeOver(mode))
            .OrderBy(item => item.Priority).ThenBy(item => item.Deadline ?? int.MaxValue)
            .ThenBy(item => item.FirstMinute).ThenBy(item => item.Id, StringComparer.Ordinal).ToArray();
        var ids = eligible.ToDictionary(item => item.Id, StringComparer.Ordinal);
        var stack = Interrupted.Where(ids.ContainsKey).ToList();
        if (eligible.Length == 0) return this with { Active = null, Interrupted = [] };
        var next = eligible[0];
        if (Active != null && ids.TryGetValue(Active, out var current))
        {
            if (current.Origin == FinanceOrigin.RequiredStory && next.Priority == current.Priority) next = current;
            if (next.Id != Active && next.Priority < current.Priority) stack.Add(Active);
        }
        else if (stack.Count != 0 && ids[stack[^1]].Priority <= next.Priority)
        {
            next = ids[stack[^1]];
        }
        stack.Remove(next.Id);
        return this with { Active = next.Id, Interrupted = [.. stack] };
    }

    public EmergencyQueue Advance(long minutes, bool secondaryAuthorized)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minutes);
        if (Active != null)
            return this with { Progress = Progress.SetItem(Active, checked(Progress.GetValueOrDefault(Active) + minutes)) };
        var second = checked((secondaryAuthorized ? minutes : 0L) + Regular.HalfMinute);
        return this with
        {
            Regular = new(checked(Regular.Primary + minutes), checked(Regular.Secondary + second / 2), (int)(second % 2))
        };
    }
}
