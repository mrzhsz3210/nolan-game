namespace Nolan.EmpireEconomy;

/// <summary>行业试算的月末对照。金额为洛朗，物量为基期洛朗等价量。供验收查看，不授予角色额外知情权。</summary>
public readonly record struct IndustryReading(
    decimal Plan, decimal CapacityShort, decimal BreakdownShort, decimal CrewShort,
    decimal FundingShort, decimal MaterialShort, decimal Worked, decimal Idle, decimal SpellEffect,
    decimal UnfilledOrders, decimal OrderedImports, decimal InputPurchases, decimal RawBalance,
    decimal Receivable, decimal Payable, decimal OperatingSurplus, decimal LaborShare,
    decimal Repair, decimal Refit, decimal RefitUnfilled, decimal Expansion, decimal AwaitingAssembly,
    decimal PendingCapacity, int CommissionMonth, decimal Field, decimal LastHarvest, decimal SeasonReserve)
{
    public decimal Short => CapacityShort + BreakdownShort + CrewShort + FundingShort + MaterialShort;
}

public sealed partial class IndustryModule
{
    /// <summary>Read(b, b.Cities[1].Firms[6]) 读取铎林机械业。不推进时间，不做任何收付。</summary>
    public static IndustryReading Read(Book b, Firm f)
    {
        var x = new Cell(b, f);
        decimal repair = x.Read("repair");
        decimal refit = x.Read("refit");
        return new(f.Plan, x.Read("capacityShort"), x.Read("breakdownShort"), x.Read("crewShort"),
            x.Read("fundingShort"), x.Read("materialShort"), x.Read("worked"), x.Read("idle"),
            x.Read("spellEffect"), Positive(f.Requested - f.Sold), x.Read("imported"), x.Read("purchases"),
            x.Read("raw"), x.Read("receivable"), x.Read("payable"), x.Read("profit"), x.Read("sharing"),
            repair, refit, x.Read("refitUnfilled"), f.Invest - repair - refit,
            x.Read("kit"), x.Read("pending"), (int)x.Read("commission"),
            x.Read("field"), x.Read("lastHarvest"), x.Read("seasonReserve"));
    }
}
