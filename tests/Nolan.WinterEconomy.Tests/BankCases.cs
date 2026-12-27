using Nolan.Core.Winter.Economy;

internal static partial class Program
{
    private static void CapitalAndCash()
    {
        var bank = new BankLedger(200, 800, 100, 900, LocalFloor: 120);
        Check(bank.Ready && bank.Transferable == 65 && bank.Capital == 200);
        var loan = bank.Lend(100, true);
        Check(loan.Deposits == 1000 && loan.Loans == 900 && loan.Cash == bank.Cash && loan.Capital == 200);
        var repaid = loan.RepayFromDeposit(100, 3);
        Check(repaid.Capital == 203 && repaid.Loans == bank.Loans);
        Throws<InvalidOperationException>(() => bank.Lend(10, false));
        Throws<InvalidOperationException>(() => bank.Lend(500, true));
        var damage = bank.RecognizeLoss(250);
        Check(damage.RecognizeLoss(250).Capital == -50 && damage.WriteOff(250).Capital == -50);
        var emergency = damage.Assist(100, 100, 250);
        Check(emergency is { Cash: 0, OfficialLoan: 50, Capital: -50, Solvent: false, Ready: false });
        var rescue = emergency.Recapitalize(200, true).RepayAssistance(50);
        Check(rescue is { Capital: 150, Ready: true, OfficialLoan: 0 });
    }

    private static void InterbankTransfers()
    {
        var bank = new BankLedger(250, 800, 150, 900, LocalFloor: 200);
        var remote = new BankLedger(150, 450, 50, 600);
        var (sender, receiver) = BankLedger.Clear(bank, remote, 35, false);
        Check(sender.Cash + receiver.Cash == bank.Cash + remote.Cash && sender.Capital == bank.Capital);
        Check(sender.Deposits + receiver.Deposits == 1500);
        Throws<InvalidOperationException>(() => BankLedger.Clear(bank, remote, 51, true));
        var (lender, debtor) = BankLedger.Clear(bank, remote, 50, true);
        Check(lender.DueFromBanks == debtor.DueToBanks && lender.Capital == bank.Capital);
        var (settled, creditor) = BankLedger.SettleInterbank(debtor, lender, 50, 35);
        Check(creditor.Capital == bank.Capital - 15 && settled.DueToBanks == 0 && creditor.DueFromBanks == 0);
        var (closed, buyer) = BankLedger.Assume(settled, creditor, true);
        Check(closed is { Closed: true, Deposits: 0 } && buyer.Capital == bank.Capital + remote.Capital);
        Throws<InvalidOperationException>(() => BankLedger.Assume(closed, buyer, true));
    }

    private static void DepositProtection()
    {
        var before = new DepositCover(false, 300, 350);
        Throws<InvalidOperationException>(() => before.Pay("owner", "bank", 150, 250));
        var law = before with { InForce = true };
        var first = law.Pay("owner", "bank", 150, 250).Pay("owner", "bank", 250);
        Check(first.Fund == 50 && first.Claims[("owner", "bank")].InvestorClaim == 100);
        var other = first.Pay("owner", "second", 200);
        Check(other.Fund == 0 && other.Claims[("owner", "second")].Advanced == 50);
        var recovery = other.Recover("owner", "bank", 380);
        Check(recovery.Fund == 300 && recovery.Claims[("owner", "bank")] is { Recourse: 0, InvestorClaim: 20 });
        Throws<InvalidOperationException>(() => recovery.Recover("owner", "bank", 21));
        var guarantee = new MunicipalGuarantee("importer", 20000, 300);
        var city = new PublicPurse(12000, 20000, 0, 8000, 8000);
        var (promise, paid) = guarantee.Honor("importer", 15000, 290, city);
        Check(city.Principal == 0 && paid.Principal == 3000 && promise.Paid == 15000);
        Throws<InvalidOperationException>(() => promise.Honor("importer", 5001, 292, paid));
        Throws<InvalidOperationException>(() => promise.Honor("importer", 1000, 301, paid));
    }

    private static void CurrencyAndReserves()
    {
        var treasury = new PublicPurse(12000, 20000, 0, 8000);
        var coins = new CurrencyOffice(CurrencyRegime.Coin, 3200, 0);
        var notes = coins.Reform(CurrencyRegime.Convertible, true, 2);
        Check(notes.ConvertibleRoom == 8000);
        Throws<InvalidOperationException>(() => notes.BuyNewBond(treasury, 8000, 2));
        var allowed = notes.Authorize(9000, 8, true, true);
        Throws<InvalidOperationException>(() => allowed.BuyNewBond(treasury, 8000, 9));
        Throws<InvalidOperationException>(() => allowed.BuyNewBond(treasury with { Limit = 9000 }, 8001, 2));
        var (issuer, funded) = allowed.BuyNewBond(treasury, 8000, 2);
        Check(issuer.GovernmentHoldings == 8000 && funded is { Principal: 8000, Cash: 20000, Budget: 20000 });
        Check(funded.TryStart(20000, out var paid) && paid.Principal == 8000);
        var blocked = issuer.Reform(CurrencyRegime.Restricted, true, 3).RequestRedemption(4000, 1000);
        Check(blocked is { Outstanding: 7000, PendingRedemptions: 3000 } && blocked.ReviewDue(6));
        Throws<InvalidOperationException>(() => blocked.Reform(CurrencyRegime.Convertible, true, 6));
        var fiat = blocked.Reform(CurrencyRegime.Fiat, true, 6);
        Check(fiat.PendingRedemptions == 3000);
        Throws<InvalidOperationException>(() => fiat.RequestRedemption(1000, 1000));
        var initial = new NominalContracts(2400, 900, 700, 6000, 12000);
        var changed = initial.Redenominate(100, true);
        Check(changed.Wages / changed.Goods == initial.Wages / initial.Goods && changed.Debt == 60 && changed.Deposits == 120);
    }

    private static void Quintiles()
    {
        var past = IncomeDistribution.Measure([new(100, 12, 100, 1, 100)]);
        var result = IncomeDistribution.Measure([new(5, 20, 200, 1, 5), new(90, 20, 100, 3, 90), new(5, 30, 100, 1, 5)]);
        Check(result is { Low: 17.5m, High: 22.5m, Mean: 20, Gap: 5, Overload: .05m });
        var first = result.Review(default, true, .04m, past);
        Check(!first.Gilded && result.Review(first, true, .04m, past).Gilded);
        Check(!result.Review(first, true, .08m, null).Gilded);
        var uneven = IncomeDistribution.Measure([new(1, 10, 100, 0, 1), new(5, 40, 100, 0, 5)]);
        Check(uneven.Low == 15 && uneven.High == 40);
        Throws<ArgumentException>(() => IncomeDistribution.Measure([new(1, 10, 100, 2, 1)]));
    }
}
