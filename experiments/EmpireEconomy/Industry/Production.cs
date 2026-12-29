namespace Nolan.EmpireEconomy;

public sealed partial class IndustryModule
{
    private readonly record struct Run(decimal Gross, decimal Units, decimal Cost, decimal Shifts,
        decimal Fixed, decimal Variable, decimal FullShiftOutput);

    private static void ProduceAll(Book b, List<Cell> cells)
    {
        foreach (var x in cells)
        {
            var f = x.F;
            f.OldWages = b.Pay(f.Account, Acct.Home(f.C), f.Arrears, "补发上期欠薪");
            f.Arrears -= f.OldWages;
        }
        foreach (var x in cells) SettleSupplier(x);

        // 同时冻结开工预算。原料采购全部结束后才放出新产品，避免表序在同月形成循环供给。
        decimal[] opening = new decimal[cells.Count];
        Run[] work = new Run[cells.Count];
        for (int i = 0; i < cells.Count; i++) opening[i] = cells[i].Cash;
        // 供应稀缺时按月轮换先后，保持同种子、同月、同输入可重放。
        for (int i = 0; i < cells.Count; i++)
        {
            int j = (i + b.Month * 17) % cells.Count;
            work[j] = Prepare(cells[j], opening[j]);
        }
        for (int i = 0; i < cells.Count; i++) Complete(cells[i], work[i]);
    }

    private static Run Prepare(Cell x, decimal opening)
    {
        var b = x.B;
        var f = x.F;
        decimal season = Season(x);
        decimal shift = x.Gross * season;
        decimal condition = x.Read("damage");
        decimal accident = b.Draw(f.C, f.K, 108) < .012m + .10m * condition ? .18m : 0;
        // 备件按本月拟承做量释放，只能抵消磨损、故障和换线损失，不能直接增加额定产能。
        decimal service = Math.Min(x.Read("spares"), f.Plan * .09m);
        decimal cover = f.Plan == 0 ? 0 : Fraction(service / (f.Plan * .09m));
        // 只预估可用机况，下方按最后实际开工量消耗备件。
        decimal availability = 1 - Math.Min(.65m, (condition + accident + .035m) * (1 - .8m * cover));
        decimal productivity = Positive(f.Boost);
        decimal crew = (decimal)f.Jobs / f.BaseJobs * (1 - Fraction(f.Stop));
        decimal full = shift * productivity;
        decimal usable = Math.Min(f.Capacity * availability, crew);
        decimal possible = Math.Min(f.Plan, full * usable);
        // 从同一份计划逐项扣除，不把停工与缺料对同一工班的损失相加。施术系数只作用于生产率。
        decimal installed = Math.Min(f.Plan, full * f.Capacity);
        decimal ready = Math.Min(installed, full * f.Capacity * availability);
        x.Write("capacityShort", f.Plan - Round(installed));
        x.Write("breakdownShort", Round(installed) - Round(ready));
        x.Write("crewShort", Round(ready) - Round(possible));
        x.Write("spellEffect", Round(possible) - Round(Math.Min(f.Plan, shift * usable)));

        // 固定工按停工约定保留部分底薪。罢工只扣本来能排到的班；施术增效已由 Arcana 核过资格。
        decimal rates = x.Read("wage", 1);
        decimal guaranteed = (1 - f.TempShare) * (f.K == Crops ? .20m : .18m);
        decimal fixedPay = x.MonthWage * rates * guaranteed;
        decimal variable = f.BaseWage * rates * (1 - guaranteed);
        decimal unitLabor = full == 0 ? 0 : variable * f.BaseJobs / full;
        decimal ratio = Part(f.K);
        decimal quoted = Math.Clamp(x.Read("inputQuote", 1), .55m, 1.85m);
        decimal affordable = Positive(opening - fixedPay) / (unitLabor + ratio * quoted);
        decimal planned = Round(Math.Min(possible, affordable));
        decimal materialBudget = Positive(opening - fixedPay - planned * unitLabor);
        var raw = Acquire(x, planned * ratio, materialBudget);
        // 人工耕作、现场修理与咨询等可用劳动替代部分材料。缺料的工序只动用已付得起的班次，
        // 付出同样工时但交付较少。没有买主、工班或实际资金时，手工替代也无法开工。
        decimal industrial = Math.Min(planned, raw.Units / ratio);
        decimal byHand = f.K switch
        {
            Crops or 1 or 2 => .55m, 3 => .34m, 4 or 5 => .26m, Machines or Arcane => .08m,
            8 => .22m, 10 => .28m, _ => .83m
        };
        decimal manual = (planned - industrial) * byHand;
        decimal delivered = Round(industrial + manual);
        decimal worked = industrial + Math.Min(planned - industrial, manual / .75m);
        decimal shifts = full == 0 ? 0 : Math.Min(f.Jobs * (1 - Fraction(f.Stop)), worked * f.BaseJobs / full);
        decimal applied = Math.Min(service, delivered * .09m);
        x.Write("spares", x.Read("spares") - applied);
        x.Write("usedSpares", applied);
        x.Write("hand", Round(manual));
        if (raw.Units > .01m) x.Write("inputQuote", decimal.Round(raw.Cost / raw.Units, 6));

        x.Write("fault", accident);
        x.Write("idle", Positive(full * f.Capacity * availability - delivered));
        x.Write("fundingShort", Round(possible) - planned);
        x.Write("workLimit", Round(full * crew));
        x.Write("materialShort", Round(Positive(planned - delivered)));
        return new(delivered, raw.Units, raw.Cost, shifts, fixedPay, variable, full);
    }

    private static void Complete(Cell x, Run run)
    {
        var b = x.B;
        var f = x.F;
        f.JobDays = Math.Min(Days * f.Jobs, decimal.Round(run.Shifts * Days, 6));
        // 劳动分成归入本月合同工钱，先核历期净经营结余、旧欠与周转保留款。
        decimal reserve = Math.Max(f.Normal * 1.28m, x.Read("seasonReserve"))
            + f.Loan + f.Arrears + x.Read("payable") + run.Fixed + run.Shifts * run.Variable;
        decimal share = f.Jobs == 0 || f.Arrears > 0 ? 0 : Round(Math.Min(Positive(x.Cash - reserve) * .50m,
            Math.Min(x.Read("retained") * .80m, x.MonthWage)));
        x.Write("sharing", share);
        f.Payroll = Round(run.Fixed + run.Shifts * run.Variable) + share;
        decimal current = b.Pay(f.Account, Acct.Home(f.C), f.Payroll, "当期工钱与经营劳动所得");
        f.Wages = f.OldWages + current;
        f.Arrears += f.Payroll - current;
        decimal casual = Math.Min(f.Payroll, Round(run.Shifts * f.BaseWage * x.Read("wage", 1) * f.TempShare
            + share * Math.Min(1, f.TempShare * 1.6m)));
        f.TempPaid = f.Payroll == 0 ? 0 : Round(current * casual / f.Payroll);

        decimal gross = run.Gross;
        if (f.K == Crops) gross = Field(x, gross);
        else b.Make(f, gross);
        f.Inputs = run.Cost;
        f.Real = Round(gross - run.Units);
        f.Nominal = Round(gross * f.Price) - run.Cost;
        x.Write("worked", run.Gross);
        x.Write("util", run.FullShiftOutput == 0 ? 0 :
            decimal.Round(Fraction(run.Gross / run.FullShiftOutput / f.Capacity), 6));
        x.Write("valueIn", run.Units);
    }

    // 种植业生产过程中分段确认在田产出。收获月才发出一批实粮，并按当年实收补差。
    // 田里少做的工作已通过累计数减少收获，不再另扣一次减产。
    private static decimal Field(Cell x, decimal work)
    {
        decimal prior = x.Read("field");
        decimal standing = prior + work;
        if (x.FarmMonth != 10)
        {
            x.Write("field", standing);
            return work;
        }
        var f = x.F;
        decimal weather = .94m + .12m * x.B.Draw(f.C, f.K, 241);
        decimal harvest = Round(standing * weather);
        x.B.Make(f, harvest);
        x.Write("field", 0);
        x.Write("lastHarvest", harvest);
        return harvest - prior;
    }
}
