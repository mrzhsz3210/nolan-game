namespace Nolan.Core.Assembly;

public enum AssemblyMatter
{
    Ordinary,
    MajorInstitutionalReform,
    ConstitutionalAmendment
}

/// <summary>Validated attendance tied to the roster in force at the time.</summary>
public sealed class AssemblyAttendance
{
    public AssemblyRoster Roster { get; }
    public IReadOnlySet<string> MemberIds { get; }
    public int PresentCount => MemberIds.Count;

    internal AssemblyAttendance(AssemblyRoster roster, HashSet<string> present)
    {
        Roster = roster;
        MemberIds = present.AsReadOnly();
    }

    public bool HasQuorum(AssemblyMatter matter) => PresentCount >= Roster.RequiredAttendance(matter);
}
