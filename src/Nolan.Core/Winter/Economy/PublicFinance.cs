using System.Collections.Immutable;
using Nolan.Core.Finance;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Core.Winter.Economy;

public enum BudgetItem { Relief, Postal, Administration, Defence, Works, Research, Interest, Contingency }
public enum FiscalStep { Routine, Closing, Assessment, Review, Requests, Projection, Submission, Reconsideration }

public readonly record struct Allocation(decimal Original, decimal Reserved, decimal Spent = 0,
    decimal Incoming = 0, decimal Outgoing = 0, decimal Supplement = 0)
{
    public decimal Approved => Original + Incoming - Outgoing + Supplement;
    public decimal Remaining => Approved - Spent;
    public decimal Transferable => Math.Max(0, Math.Min(Remaining - Reserved, decimal.Floor(Original * 5) / 100 - Outgoing));
}

/// <summary>立法结果由调用方给定。批准、调剂、预留、实际付款及债限互不替代。</summary>
public sealed record BudgetPlan
{
    public ImmutableDictionary<BudgetItem, Allocation> Lines { get; private init; }
    public decimal Total => Lines.Values.Sum(x => x.Approved);
    public decimal Spent => Lines.Values.Sum(x => x.Spent);

    public BudgetPlan(IEnumerable<KeyValuePair<BudgetItem, Allocation>> lines)
    {
        Lines = lines.ToImmutableDictionary();
        foreach (var (key, item) in Lines)
        {
            if (!Enum.IsDefined(key)) throw new ArgumentOutOfRangeException(nameof(lines));
            Amounts(item.Original, item.Reserved, item.Spent, item.Incoming, item.Outgoing, item.Supplement);
            if (item.Remaining < item.Reserved) throw new ArgumentException("Existing obligations exceed authority.");
        }
    }

    public static FiscalStep Stage(int month) => month switch
    {
        1 => FiscalStep.Closing, 2 => FiscalStep.Assessment, 6 => FiscalStep.Review,
        9 => FiscalStep.Requests, 10 => FiscalStep.Projection, 11 => FiscalStep.Submission,
        12 => FiscalStep.Reconsideration, >= 1 and <= 12 => FiscalStep.Routine,
        _ => throw new ArgumentOutOfRangeException(nameof(month))
    };

    public BudgetPlan Transfer(BudgetItem source, BudgetItem destination, decimal amount)
    {
        Amounts(amount);
        if (source == destination || Protected(source) || Protected(destination) ||
            amount > Lines[source].Transferable)
            throw new InvalidOperationException("Separate approval required for this transfer.");
        var donor = Lines[source];
        var receiver = Lines[destination];
        return this with { Lines = Lines.SetItem(source, donor with { Outgoing = donor.Outgoing + amount })
            .SetItem(destination, receiver with { Incoming = receiver.Incoming + amount }) };

        static bool Protected(BudgetItem i) => i is BudgetItem.Relief or BudgetItem.Interest or BudgetItem.Contingency;
    }

    public BudgetPlan Supplement(BudgetItem item, decimal amount, bool approved)
    {
        Amounts(amount);
        if (!approved) return this;
        var line = Lines[item];
        return this with { Lines = Lines.SetItem(item, line with { Supplement = line.Supplement + amount }) };
    }

    public BudgetPlan Record(BudgetItem item, decimal payment, decimal releaseReservation = 0)
    {
        Amounts(payment, releaseReservation);
        var line = Lines[item];
        if (releaseReservation > line.Reserved || releaseReservation > payment ||
            payment > line.Remaining - line.Reserved + releaseReservation)
            throw new InvalidOperationException("Not authorized.");
        return this with { Lines = Lines.SetItem(item, line with
            { Spent = line.Spent + payment, Reserved = line.Reserved - releaseReservation }) };
    }

    /// <summary>临时供给只按已剔除重叠的经常开支和到期合同。正式预算生效后扣除本年已列支额。</summary>
    public static decimal Interim(decimal necessaryRecurringAnnual, int month, decimal separateContractDue)
    {
        Amounts(necessaryRecurringAnnual, separateContractDue);
        return Period(necessaryRecurringAnnual, month) + separateContractDue;
    }
}

/// <summary>每个出资方单独持有现金、预算和债限。新项目必须整笔可支付，到期合同不足才转欠付。</summary>
public readonly record struct PublicPurse(decimal Cash, decimal Budget, decimal Principal = 0, decimal Limit = 0,
    decimal Credit = 0, decimal Placements = 0, decimal Payable = 0)
{
    public FundingQuote Quote(decimal amount)
    {
        Amounts(Budget, Payable);
        return TreasuryFacility.Quote(amount, Cash, Principal, Limit, Credit, Placements);
    }

    public bool TryStart(decimal amount, out PublicPurse next)
    {
        var quote = Quote(amount);
        if (amount > Budget || !quote.Covered)
        {
            next = this;
            return false;
        }
        next = Apply(quote, amount, Payable);
        return true;
    }

    public PublicPurse Due(decimal amount)
    {
        var quote = Quote(amount);
        if (amount > Budget) throw new InvalidOperationException("Contract must have budget authority.");
        return Apply(quote, amount, Payable + quote.Shortfall);
    }

    public PublicPurse PayArrears()
    {
        var quote = Quote(Payable);
        return Apply(quote, 0, quote.Shortfall);
    }

    private PublicPurse Apply(FundingQuote quote, decimal charged, decimal remaining) => this with
    {
        Cash = Cash - quote.Cash, Budget = Budget - charged, Principal = Principal + quote.Borrowing,
        Credit = Credit - quote.Credit, Placements = Placements - quote.Placements, Payable = remaining
    };
}

public readonly record struct JointFunding(PublicPurse Central, PublicPurse Local)
{
    public bool TryStart(decimal central, decimal local, bool localConsent, out JointFunding next)
    {
        if ((local == 0 || localConsent) && Central.TryStart(central, out var centralPaid)
            && Local.TryStart(local, out var localPaid))
        {
            next = new(centralPaid, localPaid);
            return true;
        }
        next = this;
        return false;
    }
}
