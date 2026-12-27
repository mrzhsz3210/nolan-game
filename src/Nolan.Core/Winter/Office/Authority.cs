using System.Collections.Immutable;

namespace Nolan.Core.Winter.Office;

public enum DecreeLimit { Report, MilitaryRecords, Coordination, Signature }

[Flags]
public enum Power
{
    None = 0, Chair = 1, Peruse = 2, Issue = 4, Petition = 8, Takeover = 16, SeniorPost = 32,
    Decree = Chair | Peruse | Issue | Petition, All = Decree | Takeover | SeniorPost
}

/// <summary>
/// 受托主持、经改革取得的行政职位和继位可分别核对。撤回主持权只移除敕令授予的部分。
/// 具体政体允许的行政职权由颁行的改革输入，不据头衔推导某项独立权限。
/// </summary>
public sealed record IrenaMandate
{
    public bool Decree { get; private init; }
    public bool StatutoryPost { get; private init; }
    public bool Reigned { get; private init; }
    public Power StatutoryRights { get; private init; }
    public Power CrownRights { get; private init; }
    public bool ImperialReports { get; private init; }
    public bool RestrictedRecords { get; private init; }
    private ImmutableHashSet<string> Coordination { get; init; } = [];
    private ImmutableHashSet<string> Signature { get; init; } = [];
    public Power Active => (Decree ? Power.Decree : Power.None) | StatutoryRights | CrownRights;
    public bool Holds(Power power) => power != Power.None && Active.HasFlag(power);

    public IrenaMandate ChangeDecree(bool active) => active == Decree ? this : this with
    {
        Decree = active, ImperialReports = false, RestrictedRecords = false, Coordination = [], Signature = []
    };

    public IrenaMandate Limit(DecreeLimit measure, string? project = null)
    {
        if (!Decree || string.IsNullOrWhiteSpace(project) !=
            (measure is DecreeLimit.Report or DecreeLimit.MilitaryRecords)) return this;
        return measure switch
        {
            DecreeLimit.Report => this with { ImperialReports = true },
            DecreeLimit.MilitaryRecords => this with { RestrictedRecords = true },
            DecreeLimit.Coordination => this with { Coordination = Coordination.Add(project!) },
            DecreeLimit.Signature => this with { Signature = Signature.Add(project!) },
            _ => this
        };
    }

    private bool Independently(Power right) => (CrownRights | StatutoryRights).HasFlag(right);
    public bool CanRead(bool military) => Independently(Power.Peruse) || Decree && (!military || !RestrictedRecords);
    public bool CanCoordinate(string? project) => Independently(Power.Chair) ||
        Decree && (project == null || !Coordination.Contains(project));
    public bool CanSign(string? project) => Independently(Power.Issue) ||
        Decree && (project == null || !Signature.Contains(project));

    public IrenaMandate Appoint(bool reformEffective, Power legalPowers)
    {
        Validate(legalPowers);
        if (!reformEffective) return this;
        return this with { StatutoryPost = true, StatutoryRights = legalPowers };
    }

    internal IrenaMandate Vacate() => this with { StatutoryPost = false, StatutoryRights = Power.None };

    public IrenaMandate Succeed(bool successionEffective, Power crownPowers)
    {
        Validate(crownPowers);
        if (!successionEffective) return this;
        if (crownPowers == Power.None)
            throw new ArgumentException("常规继位须有实际统治权。", nameof(crownPowers));
        return ChangeDecree(false) with { Reigned = true, CrownRights = crownPowers };
    }

    private static void Validate(Power powers)
    {
        if ((powers & ~Power.All) != 0) throw new ArgumentOutOfRangeException(nameof(powers));
    }
}
