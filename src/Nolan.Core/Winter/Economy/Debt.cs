using System.Collections.Immutable;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Core.Winter.Economy;

public enum Borrower { Depositor, Central, Municipal, Business }
public enum CreditStanding { Normal, Strained, HighRisk, Defaulted }
public enum Maturity { Short, Medium, Long }
public enum Holder { Banks, Industry, Families, Residents, ForeignBanks, ForeignGovernments }

public readonly record struct CreditReview(CreditStanding Grade, int ImprovementQuarters = 0)
{
    public static CreditStanding Assess(decimal available, decimal dueNextThreeMonths,
        bool defaulted, bool exceptionalRisk = false)
    {
        Nonnegative(available);
        Nonnegative(dueNextThreeMonths);
        if (defaulted) return CreditStanding.Defaulted;
        if (dueNextThreeMonths == 0) return CreditStanding.Normal;
        decimal cover = available / dueNextThreeMonths;
        var rating = cover < 1 ? CreditStanding.HighRisk :
            cover < 1.25m ? CreditStanding.Strained : CreditStanding.Normal;
        return exceptionalRisk && rating < CreditStanding.HighRisk ? rating + 1 : rating;
    }

    public CreditReview Update(CreditStanding finding, bool quarter)
    {
        if (finding > Grade || finding == CreditStanding.Defaulted) return new(finding);
        if (!quarter) return this;
        if (finding == Grade) return new(Grade);
        return ImprovementQuarters >= 1 ? new(Grade - 1) : new(Grade, ImprovementQuarters + 1);
    }

    /// <summary>只对新合同报价，利率用小数。失信时普通新贷没有报价。</summary>
    public decimal? Rate(Borrower borrower, Maturity term, decimal policy = .03m)
    {
        if (Grade == CreditStanding.Defaulted) return null;
        var spread = borrower switch
        {
            Borrower.Depositor => -.02m, Borrower.Central => .01m, Borrower.Municipal => .02m,
            Borrower.Business => .03m, _ => throw new ArgumentOutOfRangeException(nameof(borrower))
        };
        decimal risk = Grade switch { CreditStanding.Strained => .02m, CreditStanding.HighRisk => .06m, _ => 0 };
        decimal duration = term switch { Maturity.Medium => .005m, Maturity.Long => .01m, _ => 0 };
        return Math.Max(0, policy + spread + risk + duration);
    }
}

/// <summary>同一发行批次保留原合同利率、本币或外币本金、原持有人权利与独立的利息余数。</summary>
public sealed record BondSeries(string Id, string Issuer, string Currency, Maturity Term, decimal Principal,
    decimal AnnualRate, int Starts, int DueMonth, ImmutableArray<decimal> Holdings,
    decimal InterestResidue = 0, int GraceMonths = 0)
{
    public BondSeries Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(Id);
        ArgumentException.ThrowIfNullOrWhiteSpace(Issuer);
        ArgumentException.ThrowIfNullOrWhiteSpace(Currency);
        Amounts(Principal);
        Nonnegative(AnnualRate);
        if (DueMonth <= Starts || GraceMonths < 0 || Holdings.Length != 6 || Holdings.Sum() != Principal ||
            Holdings.Any(x => x < 0 || Post(x) != x)) throw new ArgumentException("Invalid debt series.");
        return this;
    }

    public decimal Cost(decimal exchange) => Post(Principal * Nonnegative(exchange));

    public (decimal Posted, decimal Remainder) Interest(int activeMinutes, int monthMinutes)
    {
        if (monthMinutes <= 0 || activeMinutes < 0 || activeMinutes > monthMinutes)
            throw new ArgumentOutOfRangeException(nameof(activeMinutes));
        var exact = InterestResidue + Principal * AnnualRate * activeMinutes / monthMinutes / 12m;
        var booked = Post(exact);
        return (booked, exact - booked);
    }

    public bool Defaulted(int month, decimal unpaid, bool repudiated = false) =>
        Nonnegative(unpaid) > 0 && (repudiated || month >= DueMonth + GraceMonths);

    /// <summary>同额置换优先交割，未获认购部分依旧到期。还款、旧债和新债只出现一次。</summary>
    public BondRollover Rollover(int month, decimal cash, decimal accepted, decimal newRate, int newTerm)
    {
        Validate();
        Amounts(cash, accepted);
        Nonnegative(newRate);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(newTerm);
        if (month < DueMonth) throw new InvalidOperationException("Debt is not yet due.");
        var replacement = Math.Min(accepted, Principal);
        var repaid = Math.Min(cash, Principal - replacement);
        var remaining = Principal - replacement - repaid;
        // 先配给同意续作的持有人，剩余权利中再清偿现金。分别独立分摊两次会把余下的一赫勒给错人。
        var issued = Split(replacement, Holdings.AsSpan());
        var outstanding = Holdings.Zip(issued, (claim, renewedPart) => claim - renewedPart).ToArray();
        var renewed = replacement > 0 ? this with
        {
            Id = $"{Id}/{month}", Principal = replacement, AnnualRate = newRate, Starts = month,
            DueMonth = checked(month + newTerm), Holdings = issued, InterestResidue = 0
        } : null;
        var old = remaining == 0 ? null : this with
        {
            Principal = remaining, Holdings = Split(remaining, outstanding)
        };
        return new(renewed, old, repaid);
    }

    public DebtAgreement Restructure(int newMaturity, decimal haircut, decimal newRate, bool approved, bool consent)
    {
        Validate();
        if (!approved || !consent) return new(this, [0, 0, 0, 0, 0, 0]);
        ArgumentOutOfRangeException.ThrowIfLessThan(newMaturity, DueMonth);
        Nonnegative(newRate);
        var losses = Split(Post(Principal * Fraction(haircut)), Holdings.AsSpan());
        var adjusted = this with
        {
            DueMonth = newMaturity, AnnualRate = newRate, Principal = Principal - losses.Sum(),
            Holdings = [.. Holdings.Zip(losses, (claim, loss) => claim - loss)]
        };
        return new(adjusted.Validate(), losses);
    }
}

public readonly record struct BondRollover(BondSeries? New, BondSeries? Unpaid, decimal CashPaid);
public readonly record struct DebtAgreement(BondSeries Revised, ImmutableArray<decimal> Losses);

/// <summary>固定利息按合同逐批结转，首年对照中的到期本金按原条件等额续作。</summary>
public sealed record DebtBook(int ClosedThrough, ImmutableArray<BondSeries> Series)
{
    public decimal Principal => Series.Sum(x => x.Principal);

    public (DebtBook Book, decimal Interest, decimal Rolled) Close(int month)
    {
        if (month != ClosedThrough + 1) throw new InvalidOperationException("Debt period already closed or skipped.");
        decimal interest = 0, rolled = 0;
        var records = ImmutableArray.CreateBuilder<BondSeries>(Series.Length);
        foreach (var bond in Series)
        {
            if (month <= bond.Starts)
            {
                records.Add(bond);
                continue;
            }
            var (charge, remainder) = bond.Interest(1, 1);
            interest += charge;
            if (month == bond.DueMonth)
            {
                var renewed = bond.Rollover(month, 0, bond.Principal, bond.AnnualRate, bond.DueMonth - bond.Starts);
                records.Add(renewed.New!);
                rolled += bond.Principal;
            }
            else records.Add(bond with { InterestResidue = remainder });
        }
        return (new(month, records.MoveToImmutable()), interest, rolled);
    }
}
