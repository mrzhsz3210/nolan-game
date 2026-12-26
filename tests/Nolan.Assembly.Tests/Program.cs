using System.Runtime.CompilerServices;
using Nolan.Core.Assembly;
using static Nolan.Core.Assembly.AssemblyMatter;

int checks = 0;
try
{
    QuorumAcrossVacanciesAndRegistration();
    SmallAndEvenRosters();
    HandoverAndReservedSeat();
    InvalidInputsLeaveRosterIntact();
    SnapshotsOwnTheirData();
    Console.WriteLine($"PASS Nolan.Assembly.Tests ({checks} checks)");
    return 0;
}
catch (Exception error)
{
    Console.Error.WriteLine($"FAIL Nolan.Assembly.Tests after {checks} checks: {error}");
    return 1;
}

void QuorumAcrossVacanciesAndRegistration()
{
    static IEnumerable<string> Members(int first, int count) =>
        Enumerable.Range(first, count).Select(i => $"m{i}");

    var full = new AssemblyRoster([
        .. Enumerable.Range(1, 44).Select(i => new AssemblySeat($"s{i}", SeatKind.Ordinary, $"m{i}")),
        new("s45", SeatKind.Reserved, "m45"),
        new("s46", SeatKind.NamedLife, "m46")
    ]);
    Check(full.StatutorySeatCount == 46 && full.IncumbentCount == 46);
    foreach (var matter in Enum.GetValues<AssemblyMatter>())
    {
        Check(full.RequiredAttendance(matter) == 24);
        Check(!full.CheckAttendance(Members(1, 23)).HasQuorum(matter));
        Check(full.CheckAttendance(Members(1, 24)).HasQuorum(matter));
    }

    var vacancies = full;
    foreach (var id in Members(1, 16))
        vacancies = vacancies.RemoveMember(id);
    Check(vacancies.StatutorySeatCount == 46 && vacancies.IncumbentCount == 30);
    Check(vacancies.Seats["s1"].MemberId is null);
    Check(vacancies.RequiredAttendance(Ordinary) == 16);
    Check(vacancies.RequiredAttendance(MajorInstitutionalReform) == 24);

    var before = vacancies.RemoveMember("m46");
    Check(before.StatutorySeatCount == 45 && before.IncumbentCount == 29);
    Check(!before.Seats.ContainsKey("s46"));
    Check(before.RequiredAttendance(Ordinary) == 15);
    Check(before.RequiredAttendance(MajorInstitutionalReform) == 23);
    Check(before.RequiredAttendance(ConstitutionalAmendment) == 23);
    Check(!before.CheckAttendance(Members(17, 14)).HasQuorum(Ordinary));
    Check(before.CheckAttendance(Members(17, 15)).HasQuorum(Ordinary));
    var at22 = before.CheckAttendance(Members(17, 22));
    Check(at22.PresentCount == 22 && at22.HasQuorum(Ordinary));
    Check(!at22.HasQuorum(MajorInstitutionalReform));
    Check(!at22.HasQuorum(ConstitutionalAmendment));
    var at23 = before.CheckAttendance(Members(17, 23));
    Check(at23.HasQuorum(MajorInstitutionalReform));
    Check(at23.HasQuorum(ConstitutionalAmendment));
    Reject(() => before.CheckAttendance(["m1"]));
    Reject(() => before.CheckAttendance(["m46"]));
    Reject(() => before.Register([new("s46", "next")]));

    var replacements = Enumerable.Range(1, 16).Select(i => new SeatRegistration($"s{i}", $"new{i}"));
    Reject(() => before.CheckAttendance(["new1"]));
    var after = before.Register(replacements);
    Check(after.StatutorySeatCount == 45 && after.IncumbentCount == 45);
    Check(after.CheckAttendance(replacements.Select(r => r.MemberId)).PresentCount == 16);
    Check(after.RequiredAttendance(Ordinary) == 23);
    Check(after.RequiredAttendance(MajorInstitutionalReform) == 23);
    Check(!after.CheckAttendance(at22.MemberIds).HasQuorum(Ordinary));
    Check(after.CheckAttendance(at23.MemberIds).HasQuorum(Ordinary));
    var withNewMember = after.CheckAttendance(at22.MemberIds.Append("new1"));
    Check(withNewMember.PresentCount == 23);
    Check(withNewMember.HasQuorum(Ordinary));
    Check(withNewMember.HasQuorum(MajorInstitutionalReform));
    Check(withNewMember.HasQuorum(ConstitutionalAmendment));
    Check(at22.Roster == before && at22.HasQuorum(Ordinary));
    Check(before.IncumbentCount == 29 && before.Seats["s1"].MemberId is null);
    Check(full.CheckAttendance(["m1", "m46"]).PresentCount == 2);
}

void SmallAndEvenRosters()
{
    var four = new AssemblyRoster([
        new("a", SeatKind.Ordinary, "x"), new("b", SeatKind.Reserved, "y"),
        new("c", SeatKind.Ordinary), new("d", SeatKind.Ordinary)
    ]);
    Check(four.RequiredAttendance(Ordinary) == 2);
    Check(four.RequiredAttendance(ConstitutionalAmendment) == 3);
    Check(!four.CheckAttendance(["x"]).HasQuorum(Ordinary));
    var both = four.CheckAttendance(["x", "y"]);
    Check(both.HasQuorum(Ordinary) && !both.HasQuorum(ConstitutionalAmendment));
    var vacant = four.RemoveMember("x").RemoveMember("y");
    Check(vacant.IncumbentCount == 0 && vacant.StatutorySeatCount == 4);
    Check(!vacant.CheckAttendance([]).HasQuorum(Ordinary));
    Check(vacant.RequiredAttendance(ConstitutionalAmendment) == 3);

    var single = new AssemblyRoster([new("a", SeatKind.NamedLife, "x")]);
    Check(single.CheckAttendance(["x"]).HasQuorum(Ordinary));
    var empty = single.RemoveMember("x");
    Check(empty.StatutorySeatCount == 0 && empty.IncumbentCount == 0);
    Check(!empty.CheckAttendance([]).HasQuorum(Ordinary));
    Check(!empty.CheckAttendance([]).HasQuorum(MajorInstitutionalReform));
    Reject(() => empty.Register([new("a", "y")]));
}

static AssemblyRoster Sample() => new([
    new("a", SeatKind.Ordinary, "x"),
    new("b", SeatKind.Reserved, "y"),
    new("c", SeatKind.NamedLife, "z")
]);

void HandoverAndReservedSeat()
{
    var old = Sample();
    SeatRegistration[] batch = [new("a", "y"), new("b", "w")];
    var current = old.Register(batch);
    var reversed = old.Register(batch.Reverse());
    Check(current.Seats["a"].MemberId == "y" && current.Seats["b"].MemberId == "w");
    Check(current.Seats.All(pair => reversed.Seats[pair.Key] == pair.Value));
    Check(old.CheckAttendance(["x", "y"]).PresentCount == 2);
    Reject(() => old.CheckAttendance(["w"]));
    Reject(() => current.CheckAttendance(["x"]));
    var vacant = current.RemoveMember("w");
    Check(vacant.StatutorySeatCount == 3 && vacant.IncumbentCount == 2);
    Check(vacant.Seats["b"] == new AssemblySeat("b", SeatKind.Reserved));
    Reject(() => vacant.CheckAttendance(["w"]));
    var filled = vacant.Register([new("b", "v")]);
    Check(filled.Seats["b"] == new AssemblySeat("b", SeatKind.Reserved, "v"));
    Check(filled.CheckAttendance(["v", "y", "z"]).PresentCount == 3);
}

void InvalidInputsLeaveRosterIntact()
{
    Reject(() => new AssemblyRoster([new("a", SeatKind.Ordinary), new("a", SeatKind.Reserved)]));
    Reject(() => new AssemblyRoster([new("a", SeatKind.Ordinary, "x"), new("b", SeatKind.NamedLife, "x")]));
    Reject(() => new AssemblyRoster([new("a", SeatKind.NamedLife)]));
    Reject(() => new AssemblyRoster([new(" ", SeatKind.Reserved)]));
    Reject(() => new AssemblyRoster([new("a", SeatKind.Ordinary, "")]));
    Reject(() => new AssemblyRoster([new("a", (SeatKind)999)]));

    var roster = Sample();
    Reject(() => roster.Register([new("a", "w"), new("missing", "v")]));
    Reject(() => roster.Register([new("a", "w"), new("c", "v")]));
    Reject(() => roster.Register([new("a", "w"), new("a", "v")]));
    Reject(() => roster.Register([new("a", "w"), new("b", "w")]));
    Reject(() => roster.Register([new("a", "w"), new("b", " ")]));
    Reject(() => roster.Register([new("a", null!)]));
    Reject(() => roster.Register([new("a", "y")]));
    Reject(() => roster.Register([new("a", "z")]));
    Reject(() => roster.RemoveMember("missing"));
    Reject(() => roster.CheckAttendance(["x", "x"]));
    Reject(() => roster.CheckAttendance(["x", "missing"]));
    Reject(() => roster.CheckAttendance(["x", " "]));
    Reject(() => roster.RequiredAttendance((AssemblyMatter)999));
    Check(roster.StatutorySeatCount == 3 && roster.IncumbentCount == 3);
    Check(Sample().Seats.All(pair => roster.Seats[pair.Key] == pair.Value));
    Check(roster.CheckAttendance(["x", "y", "z"]).PresentCount == 3);
    Reject(() => roster.CheckAttendance(["w"]));
}

void SnapshotsOwnTheirData()
{
    AssemblySeat[] seats = [new("a", SeatKind.Ordinary, "x")];
    var previous = new AssemblyRoster(seats);
    seats[0] = new("b", SeatKind.Reserved);
    SeatRegistration[] batch = [new("a", "y")];
    var current = previous.Register(batch);
    batch[0] = new("a", "z");
    List<string> ids = ["y"];
    var attendance = current.CheckAttendance(ids);
    ids.Clear();
    Check(previous.Seats["a"].MemberId == "x");
    Check(current.Seats["a"].MemberId == "y");
    Check(attendance.MemberIds.SetEquals(["y"]) && attendance.PresentCount == 1);
    Check(current.Seats is not IDictionary<string, AssemblySeat> map || map.IsReadOnly);
    Check(attendance.MemberIds is not ISet<string> set || set.IsReadOnly);
}

void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string? expression = null)
{
    if (!condition)
        throw new InvalidOperationException($"Expected {expression}");
    checks++;
}

void Reject(Action attempt, [CallerArgumentExpression(nameof(attempt))] string? expression = null)
{
    try
    {
        attempt();
    }
    catch (ArgumentException)
    {
        checks++;
        return;
    }
    throw new InvalidOperationException($"Expected rejection of {expression}");
}
