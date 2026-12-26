namespace Nolan.Core.Rules;

/// <summary>每过一个完整周期才增长。没有周期的账户只接受显式收支。</summary>
public sealed record ResourceAccount(
    string Id, decimal InitialBalance, decimal? Cap = null, decimal Growth = 0m, long? PeriodMinutes = null)
{
    internal bool ValidRate => Cap is not < 0 && Growth >= 0 && PeriodMinutes is not <= 0 &&
        (Growth == 0 || PeriodMinutes.HasValue);
}

/// <summary>由调用方合并各来源后的有效值。未指定的字段沿用基础值。</summary>
public readonly record struct ResourceOverride(string AccountId, decimal? Growth = null, decimal? Cap = null);

/// <summary>办理批次只收 Upfront。后续按每个完整周期收 Upkeep。</summary>
public readonly record struct ResourceCost(
    string AccountId, decimal Upfront = 0m, decimal Upkeep = 0m, long? PeriodMinutes = null)
{
    internal bool Valid => !string.IsNullOrWhiteSpace(AccountId) && Upfront >= 0 && Upkeep >= 0 &&
        PeriodMinutes is not <= 0 && (Upkeep == 0 || PeriodMinutes.HasValue);
}

/// <summary>由行动实例提供本段仍在计费的项目和计费起点，起点本身不收维持费。</summary>
public readonly record struct ActiveCost(ResourceCost Cost, long StartedMinute);

public enum SettlementOrder
{
    GrowthFirst,
    UpkeepFirst
}
