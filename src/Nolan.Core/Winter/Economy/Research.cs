using System.Collections.Immutable;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Core.Winter.Economy;

public enum Discipline { Natural, Social }
public enum Patron { Emperor, Princess }

/// <summary>速度和准确率用相对增幅，稳定度用点数。专利永续，待遇变化另看订单与雇约。</summary>
public readonly record struct Discovery(decimal Construction = 0, decimal Verification = 0,
    decimal Accuracy = 0, decimal Stability = 0, decimal Productivity = 0, int FuelDaysSaved = 0)
{
    internal Discovery Validate()
    {
        Nonnegative(Construction);
        Nonnegative(Verification);
        Fraction(Accuracy);
        Nonnegative(Stability);
        Nonnegative(Productivity);
        ArgumentOutOfRangeException.ThrowIfNegative(FuelDaysSaved);
        return this;
    }

    public static Discovery operator +(Discovery a, Discovery b) => new(a.Construction + b.Construction,
        a.Verification + b.Verification, Math.Min(1, a.Accuracy + b.Accuracy), a.Stability + b.Stability,
        a.Productivity + b.Productivity, checked(a.FuelDaysSaved + b.FuelDaysSaved));
}

public sealed record Study(string Id, string Series, int Generation, Discipline Subject, long Duration,
    decimal MonthlyCost, Discovery Effect, string? Prerequisite = null, string? Unlock = null);

public readonly record struct StudyLedger(decimal Paid = 0, decimal Payable = 0, decimal Unapproved = 0)
{
    public decimal Expense => Paid + Payable + Unapproved;

    // 补足预算先把承诺转为应付。有余额也只冲销一次，绝不在这里创设借款。
    public StudyLedger Settle(decimal additionalAuthorization, decimal cash)
    {
        Amounts(additionalAuthorization, cash);
        var newlyApproved = Math.Min(additionalAuthorization, Unapproved);
        var transfer = Math.Min(cash, Payable + newlyApproved);
        return new(Paid + transfer, Payable + newlyApproved - transfer, Unapproved - newlyApproved);
    }
}

/// <summary>同一时刻各科研槽共享下一次结题边界，便于工地与行政核查从该分钟起改变速度。</summary>
public sealed record Academy
{
    public const int DayMinutes = 1440;
    public ImmutableDictionary<string, Study> Plan { get; private init; }
    public ImmutableArray<string?> Slots { get; private init; }
    public ImmutableDictionary<string, long> Worked { get; private init; }
    public ImmutableDictionary<string, Patron> Completed { get; private init; }
    public ImmutableHashSet<string> Unlocks { get; private init; }
    public Patron Current { get; private init; }
    public Patron? SoleAuthority { get; private init; }
    public long Minute { get; private init; }
    public StudyLedger Ledger { get; private init; }
    private decimal MonthNumerator { get; init; }
    private decimal PriorExactCost { get; init; }

    public Academy(IEnumerable<Study> studies, Patron current, long minute = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minute);
        if (!Enum.IsDefined(current)) throw new ArgumentOutOfRangeException(nameof(current));
        Plan = studies.ToImmutableDictionary(x => x.Id, StringComparer.Ordinal);
        var generations = new HashSet<(string, int)>();
        foreach (var study in Plan.Values)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(study.Id);
            ArgumentException.ThrowIfNullOrWhiteSpace(study.Series);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(study.Duration);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(study.Generation);
            if (!Enum.IsDefined(study.Subject) || !generations.Add((study.Series, study.Generation)))
                throw new ArgumentException("Study series and generation must be unique.");
            Amounts(study.MonthlyCost);
            study.Effect.Validate();
            var seen = new HashSet<string> { study.Id };
            var parent = study.Prerequisite;
            while (parent != null)
            {
                if (!Plan.TryGetValue(parent, out var item) || !seen.Add(parent))
                    throw new ArgumentException($"Missing or circular prerequisite for {study.Id}.");
                parent = item.Prerequisite;
            }
        }
        Current = current;
        Minute = minute;
        Slots = [null, null];
        Worked = ImmutableDictionary<string, long>.Empty;
        Completed = ImmutableDictionary<string, Patron>.Empty;
        Unlocks = ImmutableHashSet<string>.Empty;
    }

    public Discovery Benefits => Completed.Keys.Select(id => Plan[id]).GroupBy(study => study.Series)
        .Aggregate(default(Discovery), (sum, series) => sum + series.MaxBy(x => x.Generation)!.Effect);

    public long? NextCompletion => Slots.Where(id => id != null)
        .Select(id => (long?)checked(Minute + (Plan[id!].Duration - Worked.GetValueOrDefault(id!)))).Min();

    public Patron Host(int slot)
    {
        CheckSlot(slot);
        if (SoleAuthority.HasValue) return SoleAuthority.Value;
        return slot % 2 == 0 ? Current : Current == Patron.Emperor ? Patron.Princess : Patron.Emperor;
    }

    public Academy Transfer(Patron player, Patron? soleAuthority = null)
    {
        if (!Enum.IsDefined(player) || soleAuthority is { } sole && !Enum.IsDefined(sole))
            throw new ArgumentOutOfRangeException(nameof(player));
        return this with { Current = player, SoleAuthority = soleAuthority };
    }

    public Academy Expand(bool approved) => approved && Slots.Length < 6
        ? this with { Slots = Slots.Add(null) } : throw new InvalidOperationException("Research expansion unavailable.");

    public Academy Unlock(string source)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        return this with { Unlocks = Unlocks.Add(source) };
    }

    public bool Visible(string id) => Plan.TryGetValue(id, out var target)
        && (target.Unlock == null || Unlocks.Contains(target.Unlock));

    public Academy Assign(int slot, string id)
    {
        CanArrange(slot);
        if (Slots[slot] != null || !Visible(id) || Slots.Contains(id) || Completed.ContainsKey(id))
            throw new InvalidOperationException("Study or place unavailable.");
        var target = Plan[id];
        if (slot < 2 && slot != (int)target.Subject ||
            target.Prerequisite != null && !Completed.ContainsKey(target.Prerequisite))
            throw new InvalidOperationException("Subject or prerequisite does not match.");
        return this with { Slots = Slots.SetItem(slot, id) };
    }

    public Academy Pause(int slot)
    {
        CanArrange(slot);
        return this with { Slots = Slots.SetItem(slot, null) };
    }

    public Academy Settle(decimal authorization, decimal cash) =>
        this with { Ledger = Ledger.Settle(authorization, cash) };

    public Academy AdvanceTo(long target)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(target, Minute);
        var state = this;
        while (state.Minute < target)
        {
            long? completion = state.NextCompletion;
            if (completion == null && state.MonthNumerator == 0)
                return state with { Minute = target };
            var calendar = WinterCalibration.Epoch.AddDays(checked((int)(state.Minute / DayMinutes)));
            var length = DateTime.DaysInMonth(calendar.Year, calendar.Month) * DayMinutes;
            var boundary = state.Minute - state.Minute % DayMinutes + length - (calendar.Day - 1) * DayMinutes;
            var until = Math.Min(Math.Min(target, completion ?? target), boundary);
            state = state.AdvanceInterval(until, length, until == boundary);
        }
        return state;
    }

    private Academy AdvanceInterval(long until, int monthMinutes, bool closing)
    {
        var slots = Slots;
        var worked = Worked;
        var completed = Completed;
        var numerator = MonthNumerator;
        for (int i = 0; i < Slots.Length; i++)
        {
            if (Slots[i] is not { } id) continue;
            var study = Plan[id];
            long total = Worked.GetValueOrDefault(id) + (until - Minute);
            numerator += (until - Minute) * study.MonthlyCost;
            worked = worked.SetItem(id, total);
            if (total < study.Duration) continue;
            slots = slots.SetItem(i, null);
            completed = completed.Add(id, Host(i));
        }
        var cost = PriorExactCost + numerator / monthMinutes;
        var accrual = Post(cost) - Ledger.Expense;
        return this with
        {
            Minute = until, Slots = slots, Worked = worked, Completed = completed,
            MonthNumerator = closing ? 0 : numerator, PriorExactCost = closing ? cost : PriorExactCost,
            Ledger = Ledger with { Unapproved = Ledger.Unapproved + accrual }
        };
    }

    private void CheckSlot(int slot)
    {
        if ((uint)slot >= (uint)Slots.Length) throw new ArgumentOutOfRangeException(nameof(slot));
    }

    private void CanArrange(int slot)
    {
        CheckSlot(slot);
        if (SoleAuthority != null && SoleAuthority != Current)
            throw new InvalidOperationException("Research authority was transferred.");
    }
}
