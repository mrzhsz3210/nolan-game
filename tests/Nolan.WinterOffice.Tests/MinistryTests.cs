using Nolan.Core.Winter.Office;
using static Nolan.Core.Winter.Office.Ministry;

internal static partial class Program
{
    private static void ExpansionLimits()
    {
        var desk = new AdministrativeDesk([], 100, appropriation: 2400);
        Check(desk.TotalSlots == 11 && desk.SlotCount(Interior) == 2 && desk.SlotCount(Finance) == 2);
        Check(!desk.Expand(Works, true) && !desk.GrantSlot(Works, "road"));
        Check(desk.EstablishWorks() && desk.TotalSlots == 12 && desk.SlotCount(Works) == 1);
        Check(!desk.Expand(Finance, false) && desk.PoliticalPoints == 100 && desk.Appropriation == 2400);
        Check(desk.Expand(Finance, true) && desk.TotalSlots == 13 && desk.SlotCount(Finance) == 3);
        Check(desk.Expand(Finance, true) && !desk.Expand(Finance, true) && !desk.GrantSlot(Finance, "money"));
        Check(desk.PoliticalPoints == 92 && desk.Appropriation == 2200 && desk.SlotCount(Finance) == 4);
        Check(desk.GrantSlot(Works, "road") && !desk.GrantSlot(Works, "road"));
        Check(desk.PoliticalPoints == 92 && desk.Appropriation == 2200 && desk.SlotCount(Works) == 2);
        int[] limits = [4, 4, 3, 3, 3, 2, 4, 2, 3, 4];
        foreach (var ministry in Enum.GetValues<Ministry>())
        {
            while (desk.SlotCount(ministry) < limits[(int)ministry]) Check(desk.Expand(ministry, true));
            Check(!desk.Expand(ministry, true) && desk.SlotCount(ministry) == limits[(int)ministry]);
        }
        Check(desk.TotalSlots == 32 && desk.PoliticalPoints == 24 && desk.Appropriation == 500);
        desk.AdvanceTo(Days(370));
        Check(desk.TotalSlots == 32 && desk.PoliticalPoints == 24 && desk.Appropriation == 500);
    }

    private static void ExpansionFunds()
    {
        var poor = new AdministrativeDesk([], 30, appropriation: 99);
        Check(!poor.Expand(Interior, true) && poor.PoliticalPoints == 30 && poor.Appropriation == 99);
        var littleSupport = new AdministrativeDesk([], 3, appropriation: 200);
        Check(!littleSupport.Expand(Finance, true) && littleSupport.PoliticalPoints == 3 && littleSupport.TotalSlots == 11);
        var funded = new AdministrativeDesk([
            new("appropriated", Days(10), [Finance], [], Cost: 2) { Expense = 50 },
            new("extra", Days(10), [Finance], [], Cost: 2) { Expense = 100 },
            new("audit", Days(10), [Finance], [])
        ], 30, appropriation: 110);
        funded.SetAuthority(true);
        funded.SetCoverage(Finance, .5m);
        Check(funded.DepartmentStatus(Finance) == "运转迟缓" && funded.DepartmentStatus(Justice) == "运转有序");
        Check(funded.Start("appropriated") == OfficeBlock.None && funded.Start("extra") == OfficeBlock.Expenses);
        Check(funded.PoliticalPoints == 28 && funded.Appropriation == 60 && funded.Start("audit") == OfficeBlock.None);
        funded.AdvanceTo(Days(10));
        Check(funded.WorkMinutes("audit") == Days(5) && funded.Cancel("appropriated"));
        Check(funded.SlotCount(Finance) == 2 && funded.PoliticalPoints == 28 && funded.Appropriation == 60);
        funded.SetCoverage(Finance, 1);
        funded.AdvanceTo(Days(15));
        Check(funded.CompletedAt("audit") == Days(15) && funded.Vacancies(Finance) == 2);
        foreach (var ministry in Enum.GetValues<Ministry>().Where(m => m != Works))
            funded.SetCoverage(ministry, 0);
        Check(funded.GovernmentStatus == "运转迟缓" && funded.TotalSlots == 11);
        Throws<ArgumentOutOfRangeException>(() => funded.SetCoverage(Army, 1.5m));
    }

    private static void JointAndSplit()
    {
        var joint = Admin();
        joint.SetEfficiency(Interior, 140);
        joint.SetEfficiency(Finance, 60);
        Check(joint.Start("joint") == OfficeBlock.None);
        joint.AdvanceTo(Days(10));
        Check(joint.CompletedAt("joint") == Days(10));
        var thirds = new AdministrativeDesk([new("joint", 301, [Finance, Interior, Commerce], [])], 30);
        thirds.SetAuthority(true);
        thirds.SetEfficiency(Finance, 101);
        Check(thirds.Start("joint") == OfficeBlock.None);
        var quick = thirds.Fork();
        quick.AdvanceTo(300);
        for (int i = 1; i <= 300; i++) thirds.AdvanceTo(i);
        Check(quick.CompletedAt("joint") == 300 && thirds.CompletedAt("joint") == 300);

        var split = new AdministrativeDesk([
            new("survey", Days(12), [Works], []),
            new("pledges", Days(19), [Finance], []),
            new("talks", Days(2), [], ["survey", "pledges"])
        ], 10);
        split.EstablishWorks();
        split.SetAuthority(true);
        Check(split.Start("survey") == OfficeBlock.None && split.Start("pledges") == OfficeBlock.None);
        split.AdvanceTo(Days(12));
        Check(split.Vacancies(Works) == 1 && split.Vacancies(Finance) == 1);
        Check(split.Start("talks") == OfficeBlock.Prerequisite);
        split.AdvanceTo(Days(19));
        Check(split.Vacancies(Finance) == 2 && split.Start("talks") == OfficeBlock.None);
        split.AdvanceTo(Days(21));
        Check(split.CompletedAt("talks") == Days(21));
    }
}
