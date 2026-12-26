using Nolan.Core.Chance;
using Nolan.Core.Decisions;
using Nolan.Core.Operations;
using Nolan.Core.Rules;
using Nolan.Core.Statuses;

namespace Nolan.Content.Examples;

/// <summary>白榆仓场的内存联调输入。金额、时点、修正、文字和随机参数均为试算。</summary>
public static class GranaryExample
{
    public const long Day = 1440, ReviewAt = 20 * Day, FinishAt = 45 * Day;
    public const decimal PoliticalCost = 25m, CentralCost = 20000m, LocalCost = 10000m;
    public const string City = "white-elm", Expansion = "expand-granary", Survey = "inspect-granary";
    public const string Points = "political", Budget = "budget", Cash = "treasury", Local = "white-elm-funds";
    public const string Freight = "freight", Restricted = "yard-restricted", Expanded = "granary-expanded";
    public const string Archive = "white-elm-expansion-record", Permit = "authorize-works";
    public const string Review = "review", Report = "report", Reroute = "reroute", Stagger = "stagger";
    public const string DetourOrder = "white-elm-detour", TimetableOrder = "white-elm-timetable";
    public const string FirstRequest = "request-A";
    public const ulong DemoSeed = 2;

    public static readonly DecisionKey Project = new(Expansion, City);
    public static readonly DecisionKey FollowUp = new(Survey, City);

    public static OperationScenario Scenario { get; } = new(
        ActorId: "commissioner",
        Permissions: [Permit],
        Accounts:
        [
            new(new(Points, 60m), IsPublic: true),
            new(new(Budget, 50000m), IsPublic: true),
            new(new(Cash, 45000m), IsPublic: true),
            new(new(Local, 22000m), IsPublic: true),
            new(new(Freight, 0m, Growth: 100m, PeriodMinutes: Day), IsPublic: true, GrowthTargetId: City)
        ],
        Statuses: [new(Restricted, "infrastructure"), new(Expanded, "infrastructure")],
        Operations:
        [
            new(new(Expansion, FinishAt, DecisionOutcome.Success,
                [new(Review, ReviewAt), new(Report, ReviewAt, RequiresChoice: null)], Cooldown: new(2 * Day)), City)
            {
                Start = new()
                {
                    Requires = new Condition.Permission(Permit),
                    // 同一笔中央开支同时占用预算授权和现金。
                    Costs = [new(Points, PoliticalCost), new(Budget, CentralCost), new(Cash, CentralCost), new(Local, LocalCost)]
                },
                During = new(new(City, Restricted, Expansion),
                    [new("building") { Modifiers = [new(Freight, ModifierKind.Rate, -0.2m)] }]),
                Incident = new(Review, Report, 20m, new ChanceScale([new(0m, "较低"), new(50m, "较高")]),
                [
                    new(Reroute, new() { Effects = [new Effect.SetFlag(DetourOrder, true)] }),
                    new(Stagger, new() { Effects = [new Effect.SetFlag(TimetableOrder, true)] })
                ]),
                Finish = new() { Effects = [new Effect.SetFlag(Archive, true)] },
                Completed = new(new(City, Expanded, Expansion),
                    [new("open") { Modifiers = [new(Freight, ModifierKind.Flat, 10m)] }])
            },
            new(new(Survey, 0, DecisionOutcome.Success, []), City)
            {
                VisibleWhen = new Condition.Flag(Archive),
                Start = new() { Requires = new Condition.All([new Condition.Permission(Permit), new Condition.ExternalState(Expanded)]) }
            }
        ],
        Order: SettlementOrder.GrowthFirst);
}
