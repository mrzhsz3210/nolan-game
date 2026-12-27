using System.Collections.Immutable;
using Nolan.Core.Statuses;
using static Nolan.Core.Winter.Office.AuthorityClause;
using static Nolan.Core.Winter.Office.SelectionClause;
using static Nolan.Core.Winter.Office.SuccessionClause;

namespace Nolan.Core.Winter.Office;

/// <summary>整套试案选择一行。数字依次为协调效率百分点、御前干预点数和交办减压量。</summary>
public sealed record WinterConstitution(ChancellorTerms Terms, int Coordination, int Intervention, int Relief);

public static class WinterConstitutions
{
    public static ImmutableArray<WinterConstitution> Versions { get; } =
    [
        new(new(Crown,     AuthorityClause.Limited,     RemovalClause.Crown,   Leave),    1,  1, 1),
        new(new(Elected,   AuthorityClause.Limited,     RemovalClause.Report,  Leave),    3,  3, 1),
        new(new(Confirmed, AuthorityClause.Limited,     RemovalClause.Confirm, Leave),    2,  2, 1),
        new(new(Crown,     AuthorityClause.Executive,   RemovalClause.Crown,   Both),     5,  4, 2),
        new(new(Crown,     AuthorityClause.Executive,   RemovalClause.Confirm, Leave),    6,  5, 2),
        new(new(Elected,   AuthorityClause.Executive,   RemovalClause.Confirm, Leave),    9,  7, 3),
        new(new(Confirmed, AuthorityClause.Executive,   RemovalClause.Crown,   Leave),    5,  4, 3),
        new(new(Confirmed, AuthorityClause.Executive,   RemovalClause.Report,  Leave),    6,  5, 3),
        new(new(Confirmed, AuthorityClause.Executive,   RemovalClause.Confirm, Leave),    7,  6, 3),
        new(new(Confirmed, AuthorityClause.Executive,   RemovalClause.Confirm, Both),     8,  7, 3),
        new(new(Confirmed, AuthorityClause.Executive,   RemovalClause.Confirm, Interim),  8,  6, 2),
        new(new(Crown,     AuthorityClause.Responsible, RemovalClause.Report,  Interim), 10,  8, 3),
        new(new(Elected,   AuthorityClause.Responsible, RemovalClause.Confirm, Leave),   12, 10, 4),
        new(new(Confirmed, AuthorityClause.Responsible, RemovalClause.Confirm, Leave),   11,  9, 4)
    ];
}

public enum GovernmentRestraint { None, Caretaker, Deadlock }

/// <summary>按法律来源保有一项制度效果。政局变化只刷新阶段，绝不授予职权、回威望或自动增压。</summary>
public sealed class ConstitutionalSpirit
{
    private const string Target = "nolan";
    private static readonly StatusKey Crisis = new(Target, "caretaker", "winter-confidence");
    private readonly StatusKey _law;
    private StatusSession _session;
    private int _month;
    private int _balance;
    public WinterConstitution Version { get; }
    public GovernmentRestraint Restraint { get; private set; }
    public string Phase => _balance switch { > 0 => "协作", < 0 => "分歧", _ => "常态" };
    public int Count => _session.Query(Target).Length;
    public int Coordination => Amount("coordination");
    public int Intervention => Amount("intervention");
    public int Relief => Amount("delegation");

    internal ConstitutionalSpirit(ChancellorTerms terms, long enacted)
    {
        Version = WinterConstitutions.Versions.Single(v => v.Terms == terms);
        _law = new(Target, "chancellor", terms.Version);
        _session = new([new("chancellor", "national"), new("caretaker", "national")], enacted);
        _month = Month(enacted);
        Apply();
    }

    internal ConstitutionalSpirit Fork()
    {
        var copy = (ConstitutionalSpirit)MemberwiseClone();
        copy._session = StatusSession.Restore(_session.Capture());
        return copy;
    }

    private static int Month(long minute)
    {
        var day = DecreeSession.DateAt(minute);
        return day.Year * 12 + day.Month;
    }

    private int Amount(string id) => (int)ModifierCalculator.Calculate(id, 0,
        _session.Query(Target).SelectMany(item => item.Modifiers)).Value;

    private void Apply()
    {
        _session.Apply(new(_law, [new StatusStage(Phase)
        {
            Modifiers =
            [
                new("coordination", ModifierKind.Flat, Version.Coordination + 2 * _balance),
                new("intervention", ModifierKind.Flat, Version.Intervention - _balance),
                new("delegation", ModifierKind.Flat, Version.Relief)
            ]
        }]));
    }

    public bool Observe(long minute, int trust, int delegated, int disputes, bool functioning, bool majority,
        bool majorEvent = false)
    {
        int month = Month(minute);
        if (minute < _session.CurrentMinute || !majorEvent && month <= _month ||
            trust is < 0 or > 100 || delegated < 0 || disputes < 0) return false;
        _session.AdvanceTo(minute);
        _month = month;
        _balance = !functioning || disputes >= 2 || trust < 40 ||
            Version.Terms.Authority == Responsible && !majority ? -1 :
            trust >= 60 && delegated >= 2 && disputes == 0 && majority ? 1 : 0;
        Apply();
        return true;
    }

    internal void Restrict(long minute, GovernmentRestraint restraint)
    {
        _session.AdvanceTo(minute);
        Restraint = restraint;
        if (restraint == GovernmentRestraint.None)
            _session.Remove(Crisis);
        else
            _session.Apply(new(Crisis, [new StatusStage(restraint.ToString())
            {
                Modifiers = [new("coordination", ModifierKind.Flat, restraint == GovernmentRestraint.Caretaker ? -15 : -20)]
            }]));
    }
}
