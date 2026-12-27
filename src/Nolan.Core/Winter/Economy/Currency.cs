using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Core.Winter.Economy;

public enum CurrencyRegime { Coin, Convertible, Restricted, Fiat }

/// <summary>发行、临时救急和国库支付分别记账。单位为洛朗，已印但未投放的票券不计在外流通。</summary>
public sealed record CurrencyOffice(CurrencyRegime Regime, decimal Reserves, decimal Outstanding,
    decimal PendingRedemptions = 0, int? ReviewMonth = null, decimal GovernmentHoldings = 0,
    decimal EmergencyQuota = 0, int? AuthorityEnds = null)
{
    public decimal ConvertibleRoom => Math.Max(0, decimal.Floor((Reserves / .4m - Outstanding) * 100) / 100);
    public bool ReviewDue(int month) => Regime == CurrencyRegime.Restricted && month >= ReviewMonth;

    public CurrencyOffice Reform(CurrencyRegime next, bool lawEffective, int month)
    {
        if (!lawEffective || (Regime, next) is not
            ((CurrencyRegime.Coin, CurrencyRegime.Convertible)
            or (CurrencyRegime.Convertible, CurrencyRegime.Restricted or CurrencyRegime.Fiat)
            or (CurrencyRegime.Restricted, CurrencyRegime.Fiat or CurrencyRegime.Convertible)))
            throw new InvalidOperationException("Currency law unavailable.");
        if (next == CurrencyRegime.Convertible && (PendingRedemptions != 0 || Reserves < .40m * Outstanding))
            throw new InvalidOperationException("Redemption commitments have not been restored.");
        return this with { Regime = next, ReviewMonth = next == CurrencyRegime.Restricted ? month + 3 : null };
    }

    public CurrencyOffice RequestRedemption(decimal request, decimal limit)
    {
        Amounts(request, limit);
        if (Regime is CurrencyRegime.Coin or CurrencyRegime.Fiat && request > 0 ||
            request + PendingRedemptions > Outstanding)
            throw new InvalidOperationException("No such redemption right.");
        var queue = PendingRedemptions + request;
        var paid = Math.Min(Reserves, Regime == CurrencyRegime.Restricted ? Math.Min(queue, limit) : queue);
        return this with { Reserves = Reserves - paid, Outstanding = Outstanding - paid, PendingRedemptions = queue - paid };
    }

    public CurrencyOffice Authorize(decimal quota, int endMonth, bool law, bool approved)
    {
        Amounts(quota);
        if (!law || !approved) throw new InvalidOperationException("Emergency financing needs law and approval.");
        return this with { EmergencyQuota = quota, AuthorityEnds = endMonth };
    }

    public (CurrencyOffice Issuer, PublicPurse Public) BuyNewBond(PublicPurse treasury, decimal amount, int month)
    {
        Amounts(amount);
        if (AuthorityEnds == null || month > AuthorityEnds || EmergencyQuota < amount ||
            Regime == CurrencyRegime.Coin || amount > Math.Max(0, treasury.Limit - treasury.Principal) ||
            (Regime != CurrencyRegime.Fiat && amount > ConvertibleRoom))
            throw new InvalidOperationException("New issue is not authorized or lacks cover.");
        return (this with
        {
            GovernmentHoldings = GovernmentHoldings + amount,
            Outstanding = Outstanding + amount, EmergencyQuota = EmergencyQuota - amount
        }, treasury with { Cash = treasury.Cash + amount, Principal = treasury.Principal + amount });
    }
}

/// <summary>货币重订统一换算各类合同价格。法定比例不改变真实购买力和原债权排序。</summary>
public readonly record struct NominalContracts(decimal Wages, decimal Goods, decimal Rent, decimal Debt,
    decimal Deposits)
{
    public NominalContracts Redenominate(decimal factor, bool authorized)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(factor);
        if (!authorized) throw new InvalidOperationException("Currency reform not in force.");
        return new(Post(Wages / factor), Post(Goods / factor), Post(Rent / factor),
            Post(Debt / factor), Post(Deposits / factor));
    }
}
