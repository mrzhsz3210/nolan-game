using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.Academy;
using static Nolan.Content.Winter.Economy.WorksTrial;

internal static partial class Program
{
    private static void BudgetRules()
    {
        var initial = new BudgetPlan(new Dictionary<BudgetItem, Allocation>
        {
            [BudgetItem.Works] = new(1000, 700), [BudgetItem.Research] = new(100, 0),
            [BudgetItem.Relief] = new(500, 0), [BudgetItem.Postal] = new(1000, 980)
        });
        var plan = initial.Transfer(BudgetItem.Works, BudgetItem.Research, 31)
            .Transfer(BudgetItem.Works, BudgetItem.Research, 19);
        Check(plan.Total == initial.Total && plan.Lines[BudgetItem.Research].Remaining == 150);
        Throws<InvalidOperationException>(() => plan.Transfer(BudgetItem.Works, BudgetItem.Research, .01m));
        Throws<InvalidOperationException>(() => plan.Transfer(BudgetItem.Relief, BudgetItem.Works, 1));
        Throws<InvalidOperationException>(() => plan.Transfer(BudgetItem.Postal, BudgetItem.Works, 21));
        Throws<InvalidOperationException>(() => plan.Record(BudgetItem.Works, 251));
        Check(plan.Record(BudgetItem.Works, 700, 700).Spent == 700);
        Check(plan.Supplement(BudgetItem.Works, 100, false) == plan);
        Check(plan.Supplement(BudgetItem.Works, 100, true).Total - plan.Total == 100);
        Check(BudgetPlan.Interim(1200, 1, 37) == 137);
        Check(BudgetPlan.Stage(11) == FiscalStep.Submission && BudgetPlan.Stage(12) == FiscalStep.Reconsideration);
    }

    private static void SeparateBooks()
    {
        var national = new PublicPurse(12000, 20000, 0, 8000, 5000, 3000);
        var funds = new JointFunding(national, new(10000, 10000));
        Check(funds.TryStart(20000, 10000, true, out var paid));
        Check(paid.Central is { Cash: 0, Principal: 8000, Budget: 0 } && paid.Local.Cash == 0);
        Check(!funds.TryStart(20000, 10000, false, out var refused) && funds == refused);
        Check(!funds.TryStart(20000, 10001, true, out var shortage) && funds == shortage);
        var tight = national with { Placements = 2000 };
        Check(!tight.TryStart(20000, out var denied) && denied == tight);
        var due = tight.Due(20000);
        Check(due is { Principal: 7000, Payable: 1000, Cash: 0 });
        Check((due with { Cash = 1000 }).PayArrears().PayArrears() is { Principal: 7000, Payable: 0, Cash: 0 });
        Check((national with { Principal = 9000 }).TryStart(10000, out var overLimit) && overLimit.Principal == 9000);
    }

    private static void ResearchSlots()
    {
        var initial = new Academy(Research, Patron.Princess);
        Check(initial.Slots.Length == 2 && !initial.Visible("cloth") && initial.NextCompletion == null);
        Throws<InvalidOperationException>(() => initial.Assign(1, "bridge"));
        Throws<InvalidOperationException>(() => initial.Assign(1, "ledgers"));
        Throws<InvalidOperationException>(() => initial.Assign(0, "cloth"));
        var five = initial.Expand(true).Expand(true).Expand(true);
        Check(Enumerable.Range(0, 5).Count(i => five.Host(i) == Patron.Princess) == 3);
        Throws<InvalidOperationException>(() => five.Expand(true).Expand(true));
        var two = five.Assign(0, "bridge").Assign(1, "forms");
        Throws<InvalidOperationException>(() => two.Assign(2, "bridge"));
        var partial = two.AdvanceTo(10 * DayMinutes).Pause(0).Unlock("textiles").Assign(0, "cloth");
        Check(partial.NextCompletion == 25 * DayMinutes);
        var month = partial.AdvanceTo(31 * DayMinutes);
        Check(month.Worked["bridge"] == 10 * DayMinutes && month.Completed["forms"] == Patron.Emperor);
        Check(month.Ledger.Expense == Settlement.Post((3000m + 2500 + 4200) / 31));
        var revoked = month.Transfer(Patron.Princess, Patron.Emperor);
        Throws<InvalidOperationException>(() => revoked.Assign(1, "ledgers"));
        var successor = revoked.Transfer(Patron.Emperor, Patron.Emperor).Assign(1, "ledgers").Assign(2, "bridge");
        var done = successor.AdvanceTo(71 * DayMinutes);
        Check(done.Completed.Count == 4 && done.Completed["bridge"] == Patron.Emperor);
        Check(done.Benefits is { Verification: .10m, Accuracy: .10m, Construction: .25m, Stability: 1 });
        Check(done.NextCompletion == null && done.Ledger.Paid == 0 && done.Ledger.Unapproved > 0);
        var billed = done.Settle(100, 30);
        Check(billed.Ledger is { Paid: 30, Payable: 70 } && billed.Ledger.Expense == done.Ledger.Expense);
        var settled = billed.Settle(10000, 10000).Settle(10000, 10000);
        Check(settled.Ledger.Paid == done.Ledger.Unapproved && settled.Ledger.Payable == 0);
    }

    private static void ResearchTime()
    {
        var start = new Academy(Research, Patron.Emperor).Assign(0, "bridge");
        var once = start.AdvanceTo(51 * DayMinutes);
        var steps = start;
        for (long t = 1; t < 51 * DayMinutes; t += 79)
            steps = steps.AdvanceTo(t);
        steps = steps.AdvanceTo(51 * DayMinutes);
        Check(once.Ledger == steps.Ledger && once.Benefits == steps.Benefits);
        Check(once.Ledger.Expense == Settlement.Post(300 + 300m * 19 / 29));
        Check(start.Pause(0).AdvanceTo(51 * DayMinutes).Ledger.Expense == 0);
        var cycle = Research[0] with { Prerequisite = "bridge" };
        Throws<ArgumentException>(() => new Academy([cycle], Patron.Emperor));
    }

    private static void HalfBridge()
    {
        var day = DayMinutes;
        var office = Open().Award(Bridge, true, true);
        Check(office.Free("rail-a") == 0 && office.Funding.Central.Cash == 47000);
        Check(!office.Eligible(Bridge with { Id = "second" }, true, true));
        Check(!office.Eligible(Bridge with { Id = "corps", Unit = "rail-c" }, true, false));
        var project = office.Work(Bridge.Id, 50 * day, new(200, 200, 200));
        var method = new Academy(Research, Patron.Emperor).Assign(0, "bridge").AdvanceTo(50 * day);
        Check(project.Sections[Bridge.Id].Completed == 50);
        var fast = project.Work(Bridge.Id, 40 * day, new(200, 200, 200), method.Benefits);
        var slow = project.Work(Bridge.Id, 40 * day, new(200, 200, 200));
        Check(fast.Sections[Bridge.Id].Phase == SitePhase.AwaitingInspection && slow.Sections[Bridge.Id].Completed == 90);
        Check(fast.Inspect(Bridge.Id, false) == fast && !fast.UsableRoute([Bridge.Id]));
        var accepted = fast.Inspect(Bridge.Id, true);
        Check(!accepted.Sections[Bridge.Id].Available && accepted.UsableRoute([Bridge.Id]));
        Check(!accepted.UsableRoute([Bridge.Id, "missing"]) && accepted.Free("rail-a") == 1);
        Check(accepted.Units["rail-a"].DailyCapacity == 2 && accepted.Sections[Bridge.Id].Paid == 11000);
        Check(accepted.Funding.Central.Cash == 41500 && accepted.Funding.Local.Cash == 2500);
        Throws<InvalidOperationException>(() => accepted.Inspect(Bridge.Id, true));
    }

    private static void StoppageAndRepairs()
    {
        var both = Open().Award(Dike, true, false).Award(Housing, true, true);
        var initial = both.Work(Dike.Id, 10 * DayMinutes, new(10, 10, 6));
        static WorkRoll Payroll(WorksOffice office) =>
            office.AllocateWork(Dike.Id, 10, 10, 3, 1, 1.1m, false).Roll;
        var damaged = initial.Damage(Dike.Id, 4);
        Check(Payroll(damaged).Days == 18 && damaged.Sections[Dike.Id].Repaired == 0);
        var part = damaged.Work(Dike.Id, DayMinutes / 3, new(10, 10, 10));
        Check(Payroll(part).Days == 19 && part.Sections[Dike.Id].Completed == 6);
        var repaired = damaged.Work(Dike.Id, 5 * DayMinutes, new(10, 10, 10));
        Check(repaired.Sections[Dike.Id] is { Completed: 7, Repair: 0, Repaired: 4 });
        Check(Payroll(repaired) is { Days: 33, Wages: 33 } && repaired.Funding == initial.Funding);
        var split = part.Work(Dike.Id, 5 * DayMinutes - DayMinutes / 3, new(10, 10, 10));
        Check(split.Sections[Dike.Id] == repaired.Sections[Dike.Id] && Payroll(split).Days == 33);
        var halted = repaired.Work(Dike.Id, 2 * DayMinutes, new(10, 10, 10, Permit: false));
        Check(halted.Sections[Dike.Id] is { Completed: 7, Holding: 6 } && Payroll(halted).Days == 33);
        var again = halted.Damage(Dike.Id, 1).Work(Dike.Id, DayMinutes, new(1, 1, 1));
        Check(again.Sections[Dike.Id] is { Completed: 7, Repaired: 5, Repair: 0 } && Payroll(again).Days == 36);
        var houses = halted.Work(Housing.Id, 15 * DayMinutes, new(40, 40, 40)).Inspect(Housing.Id, true);
        Check(houses.Sections[Housing.Id].Available && houses.Sections[Dike.Id].Remaining == 33);
        var union = houses.AllocateWork(Housing.Id, 10, 10, 3, 1, 1.1m, true);
        var ordinary = houses.AllocateWork(Housing.Id, 10, 10, 3, 1, 1.1m, false);
        Check(union.OrderCity == "白榆" && union.Roll.Wages == 99 && ordinary.Roll.Wages == 90);
        Throws<InvalidOperationException>(() => Open().Award(Housing, true, false));
        Throws<InvalidOperationException>(() => Open().Award(Bridge, false, true));
    }
}
