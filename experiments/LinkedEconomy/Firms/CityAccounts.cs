using System.Collections.Immutable;
using Nolan.Core.Winter.Economy;
using Nolan.Macro;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Linked;

public static partial class FirmEngine
{
    // 沿用宏观试验的三类税源和旧法。工商税以实际交货的当期金额计，普通税费当月足额征解。
    // 临工变动后按各行业入账额重核全市工商比例，不能沿用尚未减班时的预估值或叠加家庭回单。
    private static City CityAccounts(City city, City previous, int month)
    {
        var source = Receipts.Assess(city.Seed.Population.District);
        decimal reference = city.Sectors.Sum(s => s.TaxBase);
        decimal billed = city.Sectors.Where(s => s.TaxBase > 0).Sum(s => s.Revenue);
        decimal trading = (month == 1 ? 0 : previous.CommerceYtd) + (reference == 0 ? 1 : billed / reference);
        decimal ytd = Post((source.Land + source.Property) * month / 12) + Post(source.Commerce * trading / 12);
        decimal income = ytd - (month == 1 ? 0 : previous.RevenueYear);

        var levy = previous.Levy;
        var past = previous.Past;
        if (month == 1 && previous.RevenueYear > 0)
        {
            if (levy.Outstanding > 0) past = past.Add(levy);
            levy = new(previous.RevenueYear, TaxSchedule.Old.Assess(previous.RevenueYear));
        }

        // 基准经常支出按月执行。用本城现款先结经常账，再清旧缴款和二、五、八、十一月到期额。
        // 这里不动用新增银行资金；若现金不足，保留原债务、应付和未缴，不替中央确认未到款。
        var prior = previous.Purse;
        decimal authorized = month == 1 ? city.Seed.FixedExpenses : prior.Budget;
        decimal expense = Period(city.Seed.FixedExpenses, month);
        decimal cash = prior.Cash + income;
        decimal obligations = prior.Payable + expense;
        decimal paid = Math.Min(cash, obligations);
        cash -= paid;

        decimal transfer = 0;
        var unpaid = ImmutableArray.CreateBuilder<Levy>();
        foreach (var old in past)
        {
            var balance = Pay(old, old.Outstanding);
            if (balance.Outstanding > 0) unpaid.Add(balance);
        }
        int installments = (month + 1) / 3;
        decimal due = Post(levy.Due * installments / 4);
        levy = Pay(levy, due - levy.Paid);
        var purse = prior with { Cash = cash, Payable = obligations - paid, Budget = authorized - expense };
        if (purse.Budget < 0 || income < 0 || cash < 0 ||
            prior.Cash + income + purse.Payable != cash + transfer + expense + prior.Payable)
            throw new InvalidOperationException("Municipal books do not reconcile.");

        return city with
        {
            CommerceYtd = trading, NewTaxes = income, RevenueYear = ytd,
            Purse = purse, Levy = levy, Past = unpaid.ToImmutable(), TaxesPaid = transfer,
            TaxDue = due - levy.Paid + unpaid.Sum(x => x.Outstanding)
        };

        Levy Pay(Levy bill, decimal outstanding)
        {
            decimal amount = Math.Min(cash, outstanding);
            transfer += amount;
            cash -= amount;
            return bill.Pay(amount);
        }
    }
}
