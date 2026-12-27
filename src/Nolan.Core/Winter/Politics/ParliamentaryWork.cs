using System.Collections.Immutable;

namespace Nolan.Core.Winter.Politics;

public sealed record DraftPlan(string Id, string Version, Motion Category, decimal Cost, int Days,
    ImmutableArray<string> Requires, bool EstablishesExecutive = false);
public sealed record DraftWork(DraftPlan Plan, DateOnly Began, DateOnly Ready);

public enum OfferOutcome { Pending, Guaranteed, TooLate, NoRepresentative }
public sealed record PendingOffer(string Id, string Case, DateOnly Filing, Speaker Target, DateOnly Began,
    DateOnly Ready, decimal Paid, OfferOutcome Outcome = OfferOutcome.Pending);

/// <summary>
/// 议事准备采用本章的整日排期。起草完成后仍要正式收件，斡旋谈妥后才计保证票。
/// 仅处理预设、按期可成交的条件，随机说服仍由 Chamber.Persuade 锁定结果。
/// </summary>
public sealed partial record Legislature
{
    public ImmutableDictionary<string, DraftWork> Drafts { get; private init; } = ImmutableDictionary<string, DraftWork>.Empty;
    public ImmutableDictionary<string, PendingOffer> Offers { get; private init; } =
        ImmutableDictionary<string, PendingOffer>.Empty;

    private void CheckFiling(string id, string version, Motion category, bool establishesExecutive)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(version);
        if (!Enum.IsDefined(category) || category == Motion.Constitution && Cities.Count != 20 ||
            establishesExecutive && category != Motion.Constitution)
            throw new ArgumentException("Invalid proposal or missing constitutional procedure.");
        if (Bills.TryGetValue(id, out var old) &&
            (old.Stage != ActStage.Defeated || old.ResubmitFrom > Today || old.Motion != category))
            throw new InvalidOperationException("Cannot submit this case again.");
    }

    public (Legislature Book, PolicyProgram Policies) Prepare(DraftPlan plan, PolicyProgram policies)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(plan.Cost);
        ArgumentOutOfRangeException.ThrowIfNegative(plan.Days);
        CheckFiling(plan.Id, plan.Version, plan.Category, plan.EstablishesExecutive);
        if (Drafts.ContainsKey(plan.Id) || plan.Requires.IsDefault || !plan.Requires.All(policies.Completed.ContainsKey))
            throw new InvalidOperationException("Duplicate draft or missing a prerequisite.");
        var work = new DraftWork(plan, Today, Today.AddDays(plan.Days));
        return (this with { Drafts = Drafts.Add(plan.Id, work) }, policies.Spend(plan.Cost));
    }

    /// <summary>试算采用会前核件。材料不足释放本案议程，尚无表决，不计御前退回或议会否决。</summary>
    public Legislature ReturnIncompleteTax(string id)
    {
        var act = AtStage(id, ActStage.Scheduled);
        if (act.Motion != Motion.Tax || !act.Record.IsEmpty || Session is not { } current || !current.Order.Contains(id))
            throw new InvalidOperationException("Only an unvoted tax proposal on this agenda may return for documents.");
        var revised = current with { Left = current.Left + act.AgendaPoints, Order = current.Order.Remove(id) };
        return Update(act with { Stage = ActStage.NeedsDocuments }) with
        {
            Sittings = Sittings.SetItem(Sittings.Length - 1, revised)
        };
    }

    /// <summary>年度预算记录所配套的准确税案及版本。其他追加、已通过的无关预算都不能借用。</summary>
    public Legislature PairTaxBudget(string budgetId, string taxId)
    {
        var tax = AtStage(taxId, ActStage.Enacted);
        var budget = AtStage(budgetId, ActStage.Filed);
        if (tax.Motion != Motion.Tax || budget.Motion != Motion.AnnualBudget || budget.PairedTax != null)
            throw new InvalidOperationException("Expected a promulgated tax act and an unpaired annual budget.");
        return Update(budget with { PairedTax = new(tax.Id, tax.TextVersion) });
    }

    public bool TaxReady(string taxId, string budgetId, string? expectedVersion = null) =>
        Bills.TryGetValue(taxId, out var tax) && tax is { Stage: ActStage.Enacted, Motion: Motion.Tax } &&
        (expectedVersion == null || tax.TextVersion == expectedVersion) &&
        Bills.TryGetValue(budgetId, out var budget) && budget is { Stage: ActStage.Enacted, Motion: Motion.AnnualBudget } &&
        budget.PairedTax == new TaxReference(tax.Id, tax.TextVersion);

    public (Legislature Book, PolicyProgram Policies) Negotiate(string offer, string bill, Speaker target,
        int days, decimal baseCost, PolicyProgram policies)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(offer);
        ArgumentOutOfRangeException.ThrowIfNegative(days);
        ArgumentOutOfRangeException.ThrowIfNegative(baseCost);
        var act = Bills[bill];
        if (!CanDiscuss(act) || !House.Deputies.Values.Any(d => d.Voice == target) ||
            Offers.ContainsKey(offer) || House.IsConfirmed(bill, target) ||
            Offers.Values.Any(e => e.Case == bill && e.Filing == act.Filed && e.Target == target &&
                e.Outcome == OfferOutcome.Pending))
            throw new InvalidOperationException("The proposal is unavailable, already under discussion or settled.");
        var work = new PendingOffer(offer, bill, act.Filed, target, Today, Today.AddDays(days), PriceOfTalk(baseCost));
        var next = this with { Offers = Offers.Add(offer, work) };
        return (next.SettleOffers(), policies.Spend(work.Paid));
    }

    private static bool CanDiscuss(Act act) =>
        act.Stage is ActStage.Filed or ActStage.Scheduled or ActStage.Returned or ActStage.BudgetPending;

    private Legislature SettleOffers()
    {
        if (Offers.IsEmpty)
            return this;
        var result = this;
        foreach (var work in Offers.Values.Where(e => e.Outcome == OfferOutcome.Pending && e.Ready <= Today)
                     .OrderBy(e => e.Ready).ThenBy(e => e.Id, StringComparer.Ordinal))
        {
            var act = Bills[work.Case];
            var outcome = act.Filed != work.Filing || !CanDiscuss(act) ? OfferOutcome.TooLate :
                !result.House.Deputies.Values.Any(d => d.Voice == work.Target) ? OfferOutcome.NoRepresentative :
                OfferOutcome.Guaranteed;
            result = result with
            {
                Offers = result.Offers.SetItem(work.Id, work with { Outcome = outcome }),
                House = outcome == OfferOutcome.Guaranteed ? result.House.Confirm(work.Case, work.Target) : result.House
            };
        }
        return result;
    }
}
