namespace Nolan.Core.Finance;

/// <summary>一场兑付中的简化银行账。贷款按预计可收回额计，申请提取的款项已包含在存款中。</summary>
public sealed record BankPosition
{
    public decimal Cash { get; }
    public decimal RecoverableLoans { get; }
    public decimal Deposits { get; }
    public decimal EmergencyDebt { get; }

    public BankPosition(decimal cash, decimal recoverableLoans, decimal deposits, decimal emergencyDebt = 0)
    {
        Cash = Money.Require(cash, nameof(cash));
        RecoverableLoans = Money.Require(recoverableLoans, nameof(recoverableLoans));
        Deposits = Money.Require(deposits, nameof(deposits));
        EmergencyDebt = Money.Require(emergencyDebt, nameof(emergencyDebt));
    }

    public decimal NetAssets => Cash + RecoverableLoans - Deposits - EmergencyDebt;

    public decimal Shortfall(decimal withdrawal)
    {
        Money.Require(withdrawal, nameof(withdrawal));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(withdrawal, Deposits);
        return Math.Max(0, withdrawal - Cash);
    }

    /// <summary>只用已获批额度中刚好够兑付的部分。未获足额批准时保留原账。</summary>
    public bool TryPay(decimal withdrawal, decimal approvedCredit, out BankPosition result)
    {
        Money.Require(approvedCredit, nameof(approvedCredit));
        decimal loan = Shortfall(withdrawal);
        if (loan > approvedCredit || !Money.Valid(EmergencyDebt + loan))
        {
            result = this;
            return false;
        }

        result = new(Cash + loan - withdrawal, RecoverableLoans, Deposits - withdrawal, EmergencyDebt + loan);
        return true;
    }
}
