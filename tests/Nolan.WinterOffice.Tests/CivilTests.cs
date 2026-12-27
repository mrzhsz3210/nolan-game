using Nolan.Core.Winter.Office;
using static Nolan.Core.Winter.Office.Ministry;

internal static partial class Program
{
    private static readonly DateOnly StartTerm = new(1028, 1, 1);
    private const string Port = "wittingen";

    private static CivilService PortClerks() => new(StartTerm, [
        new("a", Port, StartTerm.AddYears(-5), null, true, true),
        new("b", Port, StartTerm.AddYears(2), StartTerm.AddYears(3), false, true),
        new("c", Port, StartTerm, StartTerm, false),
        new("d", "baiyu", StartTerm, StartTerm, false, true)
    ]);

    private static void ExamsAndTerms()
    {
        var city = PortClerks();
        var reform = new CivilRule("practical", StartTerm.AddMonths(1), true);
        Check(!city.Enact(reform, ReformBasis.DirectionOnly) && !city.CanSit("a", Port));
        Check(city.Enact(reform, ReformBasis.EnactedByFocus) && !city.Enact(reform, ReformBasis.LawCompleted));
        Check(!city.CanSit("a", Port) && city.Spirits.Single().StageId == "examination");
        city.AdvanceTo(reform.Effective);
        Check(city.Spirits.Single().StageId == "practical");
        Check(city.CanSit("a", Port) && !city.CanSit("b", Port) && !city.CanSit("d", Port));
        Check(!city.Examine("a", Port, false) && city.Examine("a", Port, true));
        Check(!city.Examine("a", Port, true) && !city.IsElectingOfficial("a"));
        var post = new Appointment(city.Today.AddDays(10), city.Today.AddDays(30), false);
        Check(!city.Appoint("a", Port, false, post) && !city.Appoint("b", Port, true, post));
        Check(!city.Appoint("a", "baiyu", true, post) && city.Appoint("a", Port, true, post));
        Check(!city.IsElectingOfficial("a") && city.Staff(Port) == 0);
        city.AdvanceTo(post.Enters);
        Check(city.IsElectingOfficial("a") && city.Staff(Port) == 1 && city.Staff(Port, true) == 0);
        Check(city.Examine("c", Port, true) && city.Appoint("c", Port, true, post with { Acting = true }));
        Check(!city.IsElectingOfficial("c") && city.InOffice("c"));
        Check(!city.ExtendFranchise(city.Today, false) && city.ExtendFranchise(city.Today.AddYears(4), true));
        var roll = city.RegisterElection(Port)!;
        Check(roll.Electors.SequenceEqual(["a"]) && roll.Officials.SequenceEqual(["a"]) && roll.OfficialShare == 1);
        Check(city.RegisterElection(Port) == roll && !city.CanSit("b", Port));
        city.AdvanceTo(post.Trained);
        Check(city.Staff(Port, true) == 2 && city.RegisterElection(Port) == null);
        Check(city.Leave("c") && !city.IsElectingOfficial("c"));
        city.AdvanceTo(roll.NextElection);
        var next = city.RegisterElection(Port)!;
        Check(city.CanSit("b", Port) && !city.IsElectingOfficial("b"));
        Check(next.Officials.SequenceEqual(["a"]) && next.Electors.SequenceEqual(["a", "b"]) && next.OfficialShare == .5m);
        Check(roll.Electors.SequenceEqual(["a"]) && roll.NextElection == new DateOnly(1032, 2, 11));
        Check(city.Leave("a") && !city.IsElectingOfficial("a"));
    }

    private static void CivilTrainingAndPay()
    {
        var city = PortClerks();
        var desk = Admin();
        Check(city.Examine("c", Port, true));
        Check(city.Appoint("c", Port, true, new(StartTerm.AddMonths(1), StartTerm.AddMonths(2), false)));
        city.ApplyStaff(desk, Port, 90);
        Check(desk.LocalStatus(Port) == "积件待理" && city.FamilyIncome("c") == 0);
        Check(city.Enact(new("practice", StartTerm, true), ReformBasis.LawCompleted));
        Check(city.Enact(new("graduate", StartTerm.AddMonths(2), false), ReformBasis.LawCompleted));
        Check(city.CanSit("a", Port));
        city.AdvanceTo(StartTerm.AddMonths(1));
        city.ApplyStaff(desk, Port, 90);
        Check(desk.LocalStatus(Port) == "积件待理" && city.FamilyIncome("c") == 10);
        city.AdvanceTo(StartTerm.AddMonths(3));
        city.AdvanceTo(city.Today);
        city.ApplyStaff(desk, Port, 90);
        Check(desk.LocalStatus(Port) == "运转有序" && city.FamilyIncome("c") == 30);
        Check(city.AdministrativeExpense == 30 && city.FamilyIncome("a") == 0);
        Check(city.Spirits.Single().StageId == "graduate" && !city.CanSit("a", Port));
        city.Leave("c");
        city.AdvanceTo(StartTerm.AddMonths(4));
        Check(city.AdministrativeExpense == 30 && city.FamilyIncome("c") == 30);
        Throws<ArgumentOutOfRangeException>(() => city.AdvanceTo(StartTerm));
    }

    private static void MinistriesAndProjects()
    {
        var desk = Admin();
        var trust = new OfficeTrust(crown: 18, ministries: 83);
        var allocation = desk.Dependence;
        Check(allocation.Department(Works) == null && !allocation.Open("rail", Works));
        Check(desk.EstablishWorks() && allocation.Department(Works) == 0 && allocation.Open("rail", Finance));
        Check(!allocation.Open("rail", Works) && !allocation.Record("wrong", 2, Works, true, true, "rail"));
        Check(allocation.Record("talks", 2, Finance, true, true, "rail"));
        Check(!allocation.Record("talks", 2, Finance, true, false, "rail"));
        Check(allocation.Record("ledger", 2, Finance, false));
        Check(allocation.Record("appeal", 2, Interior, true));
        Check(allocation.Assignment("rail") == 3 && allocation.Department(Finance) == 0);
        Check(allocation.Department(Interior) == 0 && allocation.MonthEnd(2) && !allocation.MonthEnd(2));
        Check(allocation.Assignment("rail") == 3 && allocation.Department(Interior) == 3);
        Check(allocation.MonthEnd(50) && allocation.Department(Interior) == 3);
        Check(!allocation.Record("backdated", 30, Finance, true));
        Check(allocation.Record("routine", 51, Interior, false, true) && allocation.Overall == 3);
        var copy = desk.Fork();
        Check(copy.Dependence.Finish("rail") && copy.Dependence.Overall == 1);
        Check(allocation.Overall == 3 && copy.Dependence.Assignment("rail") == 3);
        Check(!copy.Dependence.Record("inactive", 51, Finance, true, true, "rail"));
        Check(trust[Observer.Crown] == 18 && trust[Observer.Ministries] == 83);
        Check(copy.GovernmentStatus == desk.GovernmentStatus && copy.TotalSlots == desk.TotalSlots);
    }
}
