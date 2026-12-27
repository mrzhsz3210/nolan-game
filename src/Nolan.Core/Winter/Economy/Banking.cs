using System.Collections.Immutable;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Core.Winter.Economy;

/// <summary>单列商业银行的简化总账。转账与同业拆借同时更新两家银行，地方留存要求不重复相加。</summary>
public sealed record BankLedger(decimal Cash, decimal Loans, decimal Bonds, decimal Deposits,
    decimal LocalFloor = 0, decimal DueFromBanks = 0, decimal DueToBanks = 0,
    decimal OfficialLoan = 0, decimal Impairment = 0, bool Closed = false)
{
    public decimal Capital => Cash + Loans - Impairment + Bonds + DueFromBanks - Deposits - DueToBanks - OfficialLoan;
    public decimal LiquidFloor => Math.Max(LocalFloor, Post(Deposits * .15m));
    public decimal RiskAssets => Loans - Impairment + Bonds + DueFromBanks;
    public decimal Transferable => Math.Max(0, Cash - LiquidFloor);
    public bool Solvent => Capital >= 0;
    public bool Ready => !Closed && Cash >= LiquidFloor && Capital >= .08m * RiskAssets;

    public BankLedger Validate()
    {
        Amounts(Cash, Loans, Bonds, Deposits, LocalFloor, DueFromBanks, DueToBanks, OfficialLoan, Impairment);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(Impairment, Loans);
        return this;
    }

    public BankLedger Lend(decimal amount, bool creditApproved)
    {
        Amounts(amount);
        var funded = this with { Loans = Loans + amount, Deposits = Deposits + amount };
        if (!creditApproved || !funded.Validate().Ready)
            throw new InvalidOperationException("Projected capital, clearing or approval is insufficient.");
        return funded;
    }

    public BankLedger RecognizeLoss(decimal totalEstimatedLoss)
    {
        Amounts(totalEstimatedLoss);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(totalEstimatedLoss, Loans);
        return this with { Impairment = totalEstimatedLoss };
    }

    public BankLedger WriteOff(decimal recognized)
    {
        Amounts(recognized);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(recognized, Impairment);
        return this with { Loans = Loans - recognized, Impairment = Impairment - recognized };
    }

    public BankLedger RepayFromDeposit(decimal principal, decimal interest)
    {
        Amounts(principal, interest);
        if (principal + interest > Deposits || principal > Loans - Impairment)
            throw new InvalidOperationException("Repayment exceeds balance.");
        return this with { Loans = Loans - principal, Deposits = Deposits - principal - interest };
    }

    public BankLedger Assist(decimal secured, decimal approved, decimal withdrawal)
    {
        Amounts(secured, approved, withdrawal);
        if (Closed || withdrawal > Deposits) throw new InvalidOperationException("Withdrawal unavailable.");
        var advance = Math.Max(0, withdrawal - Cash);
        if (advance > Math.Min(secured, approved)) throw new InvalidOperationException("Insufficient liquidity.");
        return this with { Cash = Cash + advance - withdrawal, OfficialLoan = OfficialLoan + advance, Deposits = Deposits - withdrawal };
    }

    public BankLedger RepayAssistance(decimal amount)
    {
        Amounts(amount);
        if (amount > OfficialLoan || amount > Transferable) throw new InvalidOperationException("Loan not repayable yet.");
        return this with { Cash = Cash - amount, OfficialLoan = OfficialLoan - amount };
    }

    public BankLedger Recapitalize(decimal paidCapital, bool approved)
    {
        Amounts(paidCapital);
        if (!approved || Closed) throw new InvalidOperationException("Capital injection unavailable.");
        return this with { Cash = Cash + paidCapital };
    }

    public static (BankLedger Sender, BankLedger Receiver) Clear(BankLedger sender, BankLedger receiver,
        decimal amount, bool interbankCredit)
    {
        Amounts(amount);
        if (sender.Closed || receiver.Closed || ReferenceEquals(sender, receiver))
            throw new InvalidOperationException("Cannot clear between these institutions.");
        if (interbankCredit)
        {
            if (amount > sender.Transferable) throw new InvalidOperationException("Funds must stay local.");
            var lender = sender with { Cash = sender.Cash - amount, DueFromBanks = sender.DueFromBanks + amount };
            if (!lender.Ready) throw new InvalidOperationException("Insufficient lending capital.");
            return (lender, receiver with { Cash = receiver.Cash + amount, DueToBanks = receiver.DueToBanks + amount });
        }
        if (amount > sender.Deposits || amount > sender.Cash) throw new InvalidOperationException("Transfer failed.");
        var sent = sender with { Cash = sender.Cash - amount, Deposits = sender.Deposits - amount };
        if (sent.Cash < sent.LocalFloor) throw new InvalidOperationException("Funds must stay local.");
        return (sent, receiver with { Cash = receiver.Cash + amount, Deposits = receiver.Deposits + amount });
    }

    public static (BankLedger Debtor, BankLedger Creditor) SettleInterbank(BankLedger debtor,
        BankLedger creditor, decimal obligation, decimal cashPaid)
    {
        Amounts(obligation, cashPaid);
        if (obligation > Math.Min(debtor.DueToBanks, creditor.DueFromBanks) || cashPaid > obligation ||
            cashPaid > debtor.Cash || ReferenceEquals(debtor, creditor))
            throw new InvalidOperationException("Invalid interbank settlement.");
        return (debtor with { Cash = debtor.Cash - cashPaid, DueToBanks = debtor.DueToBanks - obligation },
            creditor with { Cash = creditor.Cash + cashPaid, DueFromBanks = creditor.DueFromBanks - obligation });
    }

    public static (BankLedger Closed, BankLedger Acquirer) Assume(BankLedger oldBank, BankLedger buyer,
        bool authorized)
    {
        if (!authorized || oldBank.Closed || buyer.Closed || ReferenceEquals(oldBank, buyer))
            throw new InvalidOperationException("Acquisition unavailable.");
        return (new(0, 0, 0, 0, Closed: true),
            new(buyer.Cash + oldBank.Cash, buyer.Loans + oldBank.Loans, buyer.Bonds + oldBank.Bonds,
                buyer.Deposits + oldBank.Deposits, buyer.LocalFloor + oldBank.LocalFloor,
                buyer.DueFromBanks + oldBank.DueFromBanks, buyer.DueToBanks + oldBank.DueToBanks,
                buyer.OfficialLoan + oldBank.OfficialLoan, buyer.Impairment + oldBank.Impairment));
    }
}

public readonly record struct InsuranceClaim(string Person, string Bank, decimal Balance, decimal Advanced,
    decimal Recovered, decimal AdditionalPaid)
{
    public decimal Recourse => Advanced - Recovered;
    public decimal InvestorClaim => Balance - Advanced - AdditionalPaid;
}

public sealed record DepositCover(bool InForce, decimal Limit, decimal Fund)
{
    public ImmutableDictionary<(string, string), InsuranceClaim> Claims { get; private init; } =
        ImmutableDictionary<(string, string), InsuranceClaim>.Empty;

    /// <summary>按同一存款人在同一家银行合并所有网点。基金代偿后接过债权。</summary>
    public DepositCover Pay(string person, string bank, params ReadOnlySpan<decimal> accounts)
    {
        Amounts(Limit, Fund);
        Amounts(accounts);
        if (!InForce) throw new InvalidOperationException("Deposit cover law has not taken effect.");
        if (Claims.ContainsKey((person, bank))) return this;
        decimal claim = 0;
        foreach (var account in accounts) claim += account;
        var advanced = Math.Min(Fund, Math.Min(Limit, claim));
        return this with
        {
            Fund = Fund - advanced,
            Claims = Claims.Add((person, bank), new(person, bank, claim, advanced, 0, 0))
        };
    }

    public DepositCover Recover(string person, string bank, decimal amount)
    {
        Amounts(amount);
        var claim = Claims[(person, bank)];
        if (claim.Recourse + claim.InvestorClaim < amount) throw new InvalidOperationException("Claim already satisfied.");
        var fundReturn = Math.Min(amount, claim.Recourse);
        var paid = claim with
        {
            Recovered = claim.Recovered + fundReturn,
            AdditionalPaid = claim.AdditionalPaid + amount - fundReturn
        };
        return this with { Fund = Fund + fundReturn, Claims = Claims.SetItem((person, bank), paid) };
    }
}

public readonly record struct MunicipalGuarantee(string Borrower, decimal Maximum, int Expires, decimal Paid = 0)
{
    public (MunicipalGuarantee Agreement, PublicPurse City) Honor(string borrower, decimal amount, int day,
        PublicPurse city)
    {
        Amounts(amount);
        if (day > Expires || Borrower != borrower || amount > Maximum - Paid ||
            !city.TryStart(amount, out var next)) throw new InvalidOperationException("Guarantee unavailable.");
        return (this with { Paid = Paid + amount }, next);
    }
}
