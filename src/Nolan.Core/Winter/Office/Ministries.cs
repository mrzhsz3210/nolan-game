using System.Collections.Immutable;

namespace Nolan.Core.Winter.Office;

public sealed partial class AdministrativeDesk
{
    private const string Funding = "appropriation";
    private ImmutableHashSet<string> _grants = [];
    private ImmutableDictionary<Ministry, decimal> _support = ImmutableDictionary<Ministry, decimal>.Empty;

    // 第 28 章中等规模试排。所有来源的永久名额共用各自上限。
    public static (int Opening, int Limit) Establishment(Ministry department) => department switch
    {
        Ministry.Interior or Ministry.Finance => (2, 4),
        Ministry.Commerce or Ministry.Agriculture or Ministry.Education or Ministry.Army => (1, 3),
        Ministry.Justice or Ministry.Foreign => (1, 2),
        Ministry.Relief or Ministry.Works => (1, 4),
        _ => throw new ArgumentOutOfRangeException(nameof(department))
    };

    public const int ExpansionPoints = 4, ExpansionExpense = 100;
    public decimal Appropriation => _resources.Balances[Funding];
    public int SlotCount(Ministry department) => _slots.GetValueOrDefault(department);
    public int TotalSlots => _slots.Values.Sum();
    public string GovernmentStatus => Describe(_slots.Keys.Sum(d => Speed(d) * SlotCount(d)) / TotalSlots);

    private bool Room(Ministry department) => SlotCount(department) > 0 &&
        SlotCount(department) < Establishment(department).Limit;

    public bool Expand(Ministry department, bool budgetApproved)
    {
        if (!budgetApproved || !Room(department) || !Pay(ExpansionPoints, ExpansionExpense)) return false;
        _slots = _slots.SetItem(department, SlotCount(department) + 1);
        return true;
    }

    public bool GrantSlot(Ministry department, string policyEffect)
    {
        if (string.IsNullOrWhiteSpace(policyEffect) || _grants.Contains(policyEffect) || !Room(department)) return false;
        _grants = _grants.Add(policyEffect);
        _slots = _slots.SetItem(department, SlotCount(department) + 1);
        return true;
    }

    // 经常性行政经费与另案获批的专项预算分开。试算中保障率减半时，该部运转速度也减半。
    public void SetCoverage(Ministry department, decimal ratio)
    {
        if (!_slots.ContainsKey(department)) throw new ArgumentOutOfRangeException(nameof(department));
        if (ratio is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(ratio));
        _support = _support.SetItem(department, ratio);
    }

    private decimal Speed(Ministry department) =>
        decimal.Clamp(_speeds[department] * _support.GetValueOrDefault(department, 1), 25, 175);

    // 平均效率的除数固定到节点，按分子累积，避免三部合办逐分钟舍入造成完工日偏差。
    private static decimal WorkScale(OfficeNode node) => node.Hosted ? 1 :
        10_000m * node.Departments.Length * (node.Local ? 2 : 1);

    private decimal WorkPerMinute(OfficeNode node)
    {
        if (node.Hosted) return 1;
        decimal central = node.Departments.Sum(Speed);
        if (node.Local) central += _local[node.City] * node.Departments.Length;
        return central * (100 + (node.Review ? _reviewBonus : 0));
    }
}
