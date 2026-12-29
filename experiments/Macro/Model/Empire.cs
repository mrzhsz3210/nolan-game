using System.Collections.Immutable;
using Nolan.Core.Finance;
using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Macro;

/// <summary>固定试验输入，只有结算完成的月末能交接。显示层不重新执行记账。</summary>
public sealed class Empire
{
    public const decimal Envelope = 60000;
    private readonly EconomyTrial _basis = WinterCalibration.OpeningTrial();
    public Plan Plan { get; }
    public Empire(Plan plan)
    {
        plan.Check();
        Plan = plan;
    }

    public State Open()
    {
        var seed = new EconomicRun(_basis, Plan.Mode).Open();
        return new(Plan, 0, [.. seed.Cities.Select(City.Open)], seed.Treasury, seed.Loans, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0, 0, null, default, default, 0);
    }

    public State Through(State start, int month)
    {
        if (start.Trial != Plan) throw new ArgumentException("Use the matching experiment.");
        if (month < start.Month || month > 120) throw new ArgumentOutOfRangeException(nameof(month));
        while (start.Month < month) start = Next(start);
        return start;
    }

    public State Next(State prior)
    {
        if (prior.Trial != Plan || prior.Month is < 0 or >= 120 || prior.Cities.Length != 20 || prior.Debt.ClosedThrough != prior.Month)
            throw new InvalidOperationException("Expected a complete month.");
        int t = prior.Month + 1, month = prior.Month % 12 + 1;
        int offset = t - Plan.Start;
        bool experimentYear = (t - 1) / 12 == (Plan.Start - 1) / 12 && Plan.Story != Story.Quiet;
        // 除干净基准外，对照年度把六万机动费留出，按实际支付。未动用的部分留在国库。
        var authority = _basis.Authorized.Total;
        var account = prior.Treasury with { Cash = prior.FreeCash,
            Budget = month == 1 ? authority : prior.Treasury.Budget };
        account = account.PayArrears();
        decimal earmark = experimentYear ? Envelope : 0;
        decimal applied = prior.Optional;
        decimal program = 0;
        if (experimentYear && offset == -1 && Plan.Policy is Policy.Supply or Policy.Clearing or Policy.Market)
            TrySpend(Envelope);
        if (offset == -1 && Plan.Draft != null) TrySpend(Plan.Draft.UpFront);
        decimal prepared = offset == -1 ? program : prior.Prepared;
        var pulse = Pulse.Make(Plan, prior, prepared);
        var grain = Grain.Close(prior, Plan, pulse, _basis);
        decimal missing = grain.Sum(g => g.Unmet);
        var local = prior.Cities.Select((c, i) => Market.Produce(c, prior, pulse,
            grain.IsEmpty ? null : grain[i])).ToArray();
        var homes = local.Select(c => new Households(c)).ToArray();
        decimal assistance = Plan.Draft != null ? Plan.Draft.Relief * 10000m
            : Plan.Policy == Policy.Households ? Envelope : 0;
        // 这批汇总对照假设同月领清。只有实领数进入当期钱包，迟到、分批与漏领另作验收。
        decimal eligible = homes.Sum(h => h.Eligible);
        decimal verified = Post(eligible * Plan.Verified);
        bool active = experimentYear && offset is 0 or 1 && assistance > 0;
        decimal approved = active ? Math.Min(assistance / 2, verified) : 0;
        if (approved > 0) TrySpend(approved);
        decimal dispatched = active ? program : 0;
        var batch = new ReliefBatch(eligible,verified,approved,dispatched,0,0).Deliver(dispatched,dispatched);
        var grants = batch.Claimed > 0 ? Split(batch.Claimed, homes.Select(h => h.Eligible).ToArray()) : default;
        decimal transfer = 0, designated = 0;
        for (int i = 0; i < local.Length; i++)
        {
            var town = homes[i].Close(Plan, grants.IsDefault ? 0 : grants[i]);
            local[i] = Fiscal(town, month, out var relief);
            transfer += local[i].TaxesPaid;
            designated += relief;
        }
        var (debt, coupon, _) = prior.Debt.Close(t);
        var shortLoan = prior.Treasury.Principal - prior.Debt.Principal;
        decimal accrued = shortLoan * .04m / 12 + prior.InterestCarry;
        decimal interest = Post(accrued);
        decimal extra = (month == 1 ? 0 : prior.AnnualInterest) + interest;
        if (extra + earmark > _basis.Authorized.Lines[BudgetItem.Contingency].Original)
            throw new InvalidOperationException("Insufficient contingency authority.");
        decimal income = transfer + Period(_basis.OtherAnnualRevenue, month);
        // 民生先付后到的部分在同年冲销。跨年未用专款锁定，下一年只用于已授权的民生。
        decimal reliefTarget = Period(_basis.Authorized.Lines[BudgetItem.Relief].Original, month);
        decimal authorizedRelief = reliefTarget + (month == 1 ? 0 : prior.ReliefAdvanced);
        decimal remainingFund = prior.Restricted + designated;
        decimal offsetPaid = Math.Min(remainingFund, authorizedRelief);
        decimal restricted = remainingFund - offsetPaid;
        decimal advanced = authorizedRelief - offsetPaid;
        account = (account with { Cash = account.Cash + income - designated + offsetPaid }).PayArrears();
        var pending = Math.Min(Period(authority - earmark, month) + interest, account.Budget);
        account = account.Due(pending);
        decimal retired = Math.Min(shortLoan, account.Cash);
        account = account with
        {
            Cash = account.Cash - retired, Principal = account.Principal - retired,
            Credit = Math.Min(_basis.Treasury.Credit, account.Credit + retired)
        };
        if (account.Payable > 0 && advanced > 0)
            throw new InvalidOperationException("Unpaid relief requires a priority ruling outside this trial.");
        account = account with { Cash = account.Cash + restricted };
        decimal spending = program + pending + prior.Treasury.Payable - account.Payable;
        decimal workLoss = local.Sum(c => c.LocalLoss * c.Jobs) / local.Sum(c => c.Jobs);
        int entries = prior.RequiredEntries + (Plan.Story == Story.Required && offset == 0 ? 1 : 0);
        return new(Plan, t, [.. local], account, debt, income, designated, spending, coupon + interest,
            account.Principal > debt.Principal ? accrued - interest : 0, extra, applied, month == 10 ? grain.Sum(g => g.Buffer) : 0,
            grain.Sum(g => g.Unused), missing, pulse.CreditShock, pulse.Response, prior.WorkRisk.Review(new(0, workLoss)),
            prior.FoodRisk.Review(new(0, missing / _basis.FoodUses)), entries) { Harvest = grain, Prepared = prepared,
                Restricted = restricted, ReliefAdvanced = advanced, Relief = batch, Tender = prior.Tender };

        void TrySpend(decimal amount)
        {
            if (amount <= 0 || applied + amount > Envelope || account.Payable > 0) return;
            if (!account.TryStart(amount, out var paid)) return;
            account = paid;
            applied += amount;
            program += amount;
        }
    }

    private static City Fiscal(City c, int month, out decimal welfare)
    {
        var levy = c.Levy;
        var late = c.Past;
        if (month == 1 && c.RevenueYear > 0)
        {
            if (levy.Outstanding > 0) late = late.Add(levy);
            levy = new(c.RevenueYear, TaxSchedule.Old.Assess(c.RevenueYear));
        }
        // 只用上一年实际经常收入核定。经营税费按本地成交额计，拨款不进税基。
        var source = Receipts.Assess(c.Seed.Population.District);
        decimal collected = Post((source.Land + source.Property) * month / 12)
            + Post(source.Commerce * c.CommerceYtd / 12);
        decimal increment = collected - (month == 1 ? 0 : c.RevenueYear);
        var purse = c.Purse with
        {
            Cash = c.Purse.Cash + increment,
            Budget = month == 1 ? c.Seed.FixedExpenses : c.Purse.Budget
        };
        // 市库开局债息已含在日常支出。只对新增短借另算，假定另有不超过日常预算 1% 的利息授权。
        decimal temporary = c.Purse.Principal - c.Seed.Purse.Principal;
        decimal accrued = temporary * .05m / 12 + c.LoanResidue;
        decimal interest = Post(accrued);
        decimal totalInterest = (month == 1 ? 0 : c.InterestYtd) + interest;
        if (totalInterest > c.Seed.FixedExpenses * .01m)
            throw new InvalidOperationException("Local debt service requires a new authorization.");
        purse = (purse with { Budget = purse.Budget + interest }).PayArrears()
            .Due(Period(c.Seed.FixedExpenses, month)+interest);
        decimal total = 0, reserved = 0;
        var rest = ImmutableArray.CreateBuilder<Levy>();
        foreach (var old in late)
        {
            var balance = Pay(old, old.Outstanding);
            if (balance.Outstanding > 0) rest.Add(balance);
        }
        decimal due = Post(levy.Due * ((month + 1) / 3) / 4);
        levy = Pay(levy, Math.Max(0, due - levy.Paid));
        welfare = reserved;
        var drawn = purse.Principal - c.Purse.Principal;
        decimal repay = Math.Min(temporary, purse.Cash);
        purse = purse with { Cash = purse.Cash - repay, Principal = purse.Principal - repay,
            Credit = Math.Min(c.Seed.Purse.Credit, purse.Credit + repay) };
        var grade = CreditReview.Assess(purse.Cash + purse.Credit,
            Post(levy.Due / 4 + purse.Principal * .05m / 4), false, purse.Payable > 0);
        return c with
        {
            Purse = purse, Levy = levy, Past = rest.ToImmutable(), RevenueYear = collected,
            TaxDue = due - levy.Paid + rest.Sum(x => x.Outstanding), NewTaxes = increment, TaxesPaid = total,
            Credit = c.Credit.Update(grade, month % 3 == 0), LocalInterest = interest,
            InterestYtd = totalInterest, DrawnYtd = (month == 1 ? 0 : c.DrawnYtd) + drawn,
            LoanResidue = purse.Principal > c.Seed.Purse.Principal ? accrued - interest : 0
        };

        Levy Pay(Levy current, decimal amount)
        {
            decimal collectedNow = amount - purse.Quote(amount).Shortfall;
            if (!(purse with { Budget = collectedNow }).TryStart(collectedNow, out var next))
                throw new InvalidOperationException("Transfer preflight diverged.");
            purse = next with { Budget = purse.Budget };
            var result = current.Pay(collectedNow);
            total += collectedNow;
            reserved += result.Designated - current.Designated;
            return result;
        }
    }
}
