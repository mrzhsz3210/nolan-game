namespace Nolan.EmpireEconomy;

public sealed partial class HomesModule
{
    // 临工工资以企业实付明细为准。按人数估份额：两成临工家庭负担较重，少排班时先少拿工钱。
    // 已履行的月薪不再乘开工率；持证人与受训者已经在各行业人数里。
    private static void Payroll(Book b, Town c, Family[] rows, bool current)
    {
        foreach (var f in c.Firms)
        {
            decimal norm = f.BaseWage * f.BaseJobs;
            decimal temp = f.TempShare;
            int stable = f.K switch { <= 2 => Farmer, >= 11 => Professional, _ => Regular };
            rows[Heavy].Base += norm * temp * .24m;
            rows[Casual].Base += norm * temp * .76m;
            rows[stable].Base += norm * (1 - temp);
            rows[Heavy].Jobs += f.Jobs * temp * .2m;
            rows[Casual].Jobs += f.Jobs * temp * .8m;
            rows[stable].Jobs += f.Jobs * (1 - temp);
            if (!current) continue;
            decimal paid = f.Wages - f.OldWages;
            Ensure(f.TempPaid >= 0 && f.TempPaid <= paid && paid <= f.Payroll, "临工实付超出本月工资");
            decimal shifts = f.Jobs == 0 ? 0 : f.JobDays / f.Jobs;
            decimal heavyShare = .20m - .08m * Math.Clamp(1 - shifts / 24, 0, 1);
            decimal heavyWage = R(f.TempPaid * heavyShare);
            rows[Heavy].Pay += heavyWage;
            rows[Casual].Pay += f.TempPaid - heavyWage;
            rows[stable].Pay += paid - f.TempPaid;

            // TempPaid 仅含当期工资。补旧欠按原组的未付份额分配，不能全归本月固定合同。
            decimal unpaid = f.Payroll - paid;
            if (unpaid > 0 || f.OldWages > 0 || f.Arrears > 0)
            {
                string key = Key(c.Id) + $"arrears{f.K}.";
                decimal heavy = b.Get(key + "heavy"), casual = b.Get(key + "casual");
                decimal before = f.Arrears - unpaid + f.OldWages;
                Ensure(before >= f.OldWages && before >= heavy + casual, "企业积欠与家庭旧账不符");
                var recovered = Divide(f.OldWages, [heavy, casual, before - heavy - casual]);
                rows[Heavy].Pay += recovered[0];
                rows[Casual].Pay += recovered[1];
                rows[stable].Pay += recovered[2];
                // 部分实付时沿用本月临工实发占比；整月未付时，按实际出工估计临工应得份额。
                decimal estimate = paid > 0 ? f.TempPaid / paid : temp * Math.Clamp(shifts / 24, 0, 1);
                decimal newCasual = R(unpaid * estimate);
                decimal newHeavy = R(newCasual * heavyShare);
                b.Set(key + "heavy", heavy - recovered[0] + newHeavy);
                b.Set(key + "casual", casual - recovered[1] + newCasual - newHeavy);
            }
        }
    }

    private sealed record Batch(Town City, Family[] Rows, decimal[] Prices, decimal Pay,
        decimal Basic, decimal Seeking, decimal Pressure);

    private static Batch Basics(Book b, Town c)
    {
        string home = Acct.Home(c.Id), prefix = Key(c.Id);
        var rows = Rows(b, c);
        Payroll(b, c, rows, true);
        ObserveWork(b, c);
        decimal pay = rows.Sum(g => g.Pay);
        decimal opening = rows.Sum(g => g.Cash);
        decimal claims = rows.Sum(g => g.Deposit);
        Ensure(pay == c.Firms.Sum(f => f.Wages) && claims == c.Deposit + c.Withdrawn,
            "工资或取回存款不平");
        Ensure(opening + pay + c.AidPaid + c.Withdrawn + c.DepositInterest == b.Balance(home),
            "家庭账户存在未分配的收付");
        Ensure(rows.Sum(g => g.Debt.Sum()) == c.TradeDebt, "上月未结清欠账不平");
        decimal[] deposits = rows.Select(g => g.Deposit).ToArray();
        var interest = Divide(c.DepositInterest, deposits);
        // 银行已核准全城本次实际提款。优先满足月初有存款而现钱短缺的家庭，
        // 超过这一部分（如挤兑）再按其余存款份额提取，任何组都不能动用别组存款。
        var shortCash = rows.Select(g => Math.Min(g.Deposit,
            R(Math.Max(0, b.Get(g.Key + "basic", g.Base) * .35m - g.Cash)))).ToArray();
        decimal first = Math.Min(c.Withdrawn, shortCash.Sum());
        var draw = Divide(first, shortCash);
        var more = Divide(c.Withdrawn - first, deposits.Select((d, i) => d - draw[i]).ToArray());
        for (int i = 0; i < Groups; i++)
        {
            var g = rows[i];
            decimal taken = draw[i] + more[i];
            g.Cash += g.Pay + interest[i] + taken;
            g.Deposit -= taken;
            b.Set(g.Key + "drawn", taken);
            b.Set(g.Key + "interest", interest[i]);
            Ensure(g.Deposit >= 0, "取回超过本组已有存款");
        }

        decimal jobs = c.Firms.Sum(f => f.Jobs);
        decimal worked = c.Firms.Sum(f => f.JobDays);
        decimal days = jobs == 0 ? 0 : worked / jobs;
        decimal seeking = c.Jobless / Math.Max(1m, c.Jobless + jobs);
        decimal load = c.Firms.Sum(f => f.MagicDays * Math.Max(0, f.Fatigue)) / Math.Max(1m, worked);
        decimal pressure = Math.Clamp(load, 0, 1);
        decimal scale = c.Residents / Math.Max(1m, c.BaseResidents);
        var prices = Prices(c, b.Get(prefix + "housing"));
        b.Set(prefix + "days", days);
        b.Set(prefix + "load", pressure);
        b.Set(prefix + "seek", seeking);
        for (int k = 0; k < Goods; k++) b.Set(prefix + $"p{k}", prices[k]);

        // 按居民而非本月上工人数保留基本需要，求职者随家庭生活。少排班不会直接消灭需求。
        foreach (var g in rows)
        {
            decimal basic = g.Base * scale * (g.Index <= Casual ? .93m : .89m);
            for (int k = 0; k < Goods; k++)
            {
                decimal use = k == 4 ? 1 + .20m * pressure : 1;
                decimal amount = R(basic * Weight(g.Index, k) * prices[k] * use);
                g.Bills[k] = amount;
                g.Need += amount;
            }
        }
        foreach (var g in rows) b.Set(g.Key + "basic", g.Need);
        decimal coreNeed = rows.Sum(g => g.Need);
        b.Set(prefix + "basic", coreNeed);
        Support(b, c, rows, seeking);

        c.Need = coreNeed;
        Shop(b, c, rows);
        return new(c, rows, prices, pay, coreNeed, seeking, pressure);
    }

    private static void Close(Book b, Batch batch)
    {
        var (c, rows, prices, pay, coreNeed, seeking, pressure) = batch;
        string prefix = Key(c.Id), home = Acct.Home(c.Id);
        Improve(b, c, rows, prices);
        decimal due = rows.Sum(g => g.Debt.Sum());
        Ensure(c.TradeDebt + c.CreditSales - c.Repayment == due, "商铺和家庭应收不平");
        c.TradeDebt = due;
        Ensure(c.Consumption == c.CashSpent + c.CreditSales &&
            c.Consumption + c.StockGap + c.MoneyGap == c.Need, "消费、缺货及缺钱未购不平");
        Ensure(rows.Sum(g => g.Cash) == b.Balance(home) && rows.Sum(g => g.Deposit) == c.Deposit,
            "购物后家庭现金与存款不平");
        foreach (var g in rows)
        {
            Ensure(g.Cash >= 0 && g.Outlay + g.Credit + g.StockGap + g.MoneyGap == g.Need,
                "分组账不平");
            // 留下缺货后仍需购置的款和半个月周转。存够一月生活费后，不继续把买不到的货款锁成存款。
            decimal essential = g.Bills.Sum();
            decimal room = Math.Max(0, essential - g.Deposit);
            decimal free = Math.Max(0, g.Cash - g.StockGap - essential * .5m);
            g.Offer = R(Math.Min(room, free * .25m));
            c.SaveOffer += g.Offer;
            g.Save(b);
        }
        decimal purchasing = (pay + c.AidPaid + c.Mutual - rows.Sum(g => g.Dues)) / Math.Max(1m, coreNeed);
        decimal housing = c.Residents / Math.Max(1m, b.Get(prefix + "housing"));
        // 三个月比较同一城市的实际购买力、就业与居住压力，保留滚动三格。
        decimal score = purchasing - seeking - .2m * housing - .05m * pressure;
        b.Set(prefix + $"real{b.Month % 3}", score);
        b.Set(prefix + "real", (b.Get(prefix + "real0") + b.Get(prefix + "real1") +
            b.Get(prefix + "real2")) / Math.Min(b.Month, 3));
    }

    private static void Support(Book b, Town c, Family[] rows, decimal seeking)
    {
        var home = Acct.Home(c.Id);
        var union = Acct.Union(c.Id);
        decimal dues = 0;
        foreach (var g in rows)
        {
            // 试设参与率，依实际到款按章缴纳 1%。救济、旧存款等不计费。
            decimal members = g.Index switch { Heavy or Casual => .38m, Farmer => .18m,
                Regular => .44m, _ => .22m };
            g.Dues = R(g.Pay * members * .01m);
            g.Cash -= g.Dues;
            dues += g.Dues;
        }
        Ensure(b.Pay(home, union, dues, "地方工会实收会费") == dues, "会费未足额入会");
        b.Set(Key(c.Id) + "dues", dues);
        var gap = rows.Select(g => Math.Max(0, g.Need - g.Cash)).ToArray();
        var weight = gap.Sum() > 0 ? gap : rows.Select(g => g.Base).ToArray();
        if (weight.Sum() == 0) weight[Regular] = 1;
        var aid = Divide(c.AidPaid, weight);
        for (int i = 0; i < Groups; i++)
        {
            rows[i].Relief = aid[i];
            rows[i].Cash += aid[i]; // 已由财政支付，家庭这里只登记到户份额。
        }
        var f = c.Firms[Machine];
        // 只有原计划需要、停工又确实压掉的工班才据以申请专款。不得再次扣工资。
        decimal full = f.Normal * 1.5m * f.Boost;
        decimal staffed = f.BaseJobs > 0 ? (decimal)f.Jobs / f.BaseJobs : 0;
        decimal wanted = full > 0 ? Math.Min(f.Plan / full, f.Capacity) : 0;
        // 仅当停工后的出勤上限确实用尽，才把少排部分列入停工专款。
        // 计划量很足但实际出工连这一上限也未达到时，不能据此把缺料或停机损失归给罢工。
        decimal limit = 24m * f.Jobs * (1 - f.Stop);
        bool bound = f.Stop > 0 && limit > 0 && f.JobDays + .01m >= limit;
        decimal lost = bound ? Math.Max(0, Math.Min(staffed, wanted) - staffed * (1 - f.Stop)) : 0;
        decimal missed = R(f.BaseWage * Math.Min(lost * f.BaseJobs, Math.Max(0, f.Jobs - f.JobDays / 24)));
        b.Set(Key(c.Id) + "strikeBasis", missed);
        decimal arrears = c.Firms.Sum(x => x.Arrears);
        var stress = rows.Select(g => Math.Max(0, g.Need - g.Cash)).ToArray();
        // 机械工停工补助只进三组受影响的家庭。日常困难救助按扣除前述补助后的余缺分配。
        decimal stoppage = b.Pay(union, home, missed * .25m, "机械工停工互助实领");
        var strike = Divide(stoppage, [.20m * f.TempShare, .80m * f.TempShare, 0, 1 - f.TempShare, 0]);
        for (int i = 0; i < Groups; i++) stress[i] = Math.Max(0, stress[i] - strike[i]);
        // 试设会章保留开局储备应急。遇到本地已核实的缺口，月内至多动用超储四分之一。
        decimal extra = Math.Max(0, b.Balance(union) - b.Get(Key(c.Id) + "reserve"));
        decimal target = R(Math.Min(stress.Sum(), dues * Math.Clamp(seeking * 12, 0, 1)
            + arrears * .05m + extra * .25m));
        decimal normal = b.Pay(union, home, target, "地方工会日常互助实领");
        c.Mutual = stoppage + normal;
        var grants = Divide(normal, stress);
        for (int i = 0; i < Groups; i++)
        {
            rows[i].Mutual = grants[i] + strike[i];
            rows[i].Cash += rows[i].Mutual;
        }
        b.Set(Key(c.Id) + "strikePaid", stoppage);
        b.Set(Key(c.Id) + "unpaidMutual", R(missed * .25m) + target - c.Mutual);
        if (f.Stop > 0 && b.Month == b.Policy.Start)
            b.Note(c.Id, Machine, "工会", $"机械业停工比例 {f.Stop:P0}，停工互助实领 {stoppage:F2} 洛朗，日常互助实领 {normal:F2} 洛朗。");
    }

    // 存入意向不能预扣。BankClose 已转付，按各组原申请在 Migrate 对账。
    private static void SettleDeposits(Book b, Town c)
    {
        var rows = Rows(b, c);
        Ensure(c.Saved <= c.SaveOffer && c.SaveOffer == rows.Sum(g => g.Offer), "存入超过意向");
        var shares = Divide(c.Saved, rows.Select(g => g.Offer).ToArray());
        for (int i = 0; i < Groups; i++)
        {
            rows[i].Cash -= shares[i];
            rows[i].Deposit += shares[i];
            b.Set(rows[i].Key + "saved", shares[i]);
            rows[i].SaveFunds(b);
            Ensure(rows[i].Cash >= 0, "超额存入");
        }
        Ensure(rows.Sum(g => g.Cash) == b.Balance(Acct.Home(c.Id)) && rows.Sum(g => g.Deposit) == c.Deposit,
            "银行回执与分户存款不平");
    }
}
