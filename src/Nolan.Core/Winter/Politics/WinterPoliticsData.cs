using System.Collections.Immutable;
using Nolan.Core.Assembly;

namespace Nolan.Core.Winter.Politics;

/// <summary>仅用于白榆切片的合成排期、任务和票向。试排名册采用八选区和两席具名建国席。</summary>
public static class WinterPoliticsData
{
    public static readonly DateOnly Epoch = new(1028, 1, 1);
    public static readonly PoliticalRates Rates = new(90m, 500m, 1m, .02m, .01m, 96, 56, 8);
    public static readonly ReturnTerms ReturnPrices = new(5m, .02m, 2m, 60);
    public const int SpecialCost = 12, SpecialSize = 3;
    public const string Relief = "winter-supplement", Budget = "annual-budget", Previous = "postal-disclosure",
        Tax = "tax", Reform = "reform", Crown = "crown", Labor = "labor", Rural = "rural";
    public static readonly Speaker Swing = new("member-22", true);
    public static readonly PartyDispute AuditDispute = new("audit-terms", Reform, "coalition-split", ["audit"],
        MediationPrice: 6m, RequiredPolicy: PolicyIds.Mandate);
    public static readonly CityOpinion WhiteElm = new("白榆", new Dictionary<PublicCurrent, decimal>
    {
        [PublicCurrent.Monarchy] = 20, [PublicCurrent.Liberal] = 16, [PublicCurrent.Parliament] = 12,
        [PublicCurrent.Democratic] = 3, [PublicCurrent.Municipal] = 26, [PublicCurrent.State] = 5,
        [PublicCurrent.Reform] = 12, [PublicCurrent.Socialist] = 2, [PublicCurrent.Cooperative] = 2,
        [PublicCurrent.Unaligned] = 2
    });
    public static readonly OpinionEvent WorkshopLetter = new("workshop", Epoch.AddDays(10), Dissemination.Public,
        [new(PublicCurrent.Liberal, PublicCurrent.Reform, 2), new(PublicCurrent.Parliament, PublicCurrent.Reform, 3)]);
    public static readonly PromiseTerms ReviewPromise = new("register-review", Swing.Id, "正式提交名册复核令",
        Relief, PromiseTarget.IssueReview, new(1029, 1, 31), "留下未履约记录", 7);
    public static readonly Focus Mandate = Job(PolicyIds.Mandate, "授权主持政务", 7);
    public static readonly Focus Works = Job(PolicyIds.Works, "成立工务部", 28);
    public static readonly Focus Bank = Job(PolicyIds.Bank, "流动的财富", 21);
    public static readonly Focus Academy = Job(PolicyIds.Academy, "开办研究院", 28);
    public static readonly Focus Prosperity = Job(PolicyIds.Prosperity, "黄金年代", 14);
    public static readonly Focus Inspector = Job(PolicyIds.Inspector, "设立监察机关", 21);
    public static readonly Focus Shipping = Job("winter-shipping", "冬运接济", 56);
    public static readonly Focus Storage = Job("new-storage", "来岁仓储", 70);
    public static readonly Focus Coal = Job("coal", "煤荒应急", 7) with { EventOnly = true };
    public static readonly Focus BanOpening = Job("ban-begins", "议席出缺", 14) with { EventOnly = true };
    public const string RoyalParty = "imperial-party";
    public static readonly ImmutableArray<BanRoute> BanRoutes =
    [
        Route("return", "请议员复会", "递交回函", "重订议程", "再开会场"),
        Route("local", "交由诸城推举", "核收名单", "暂缓改推", "原席待补"),
        Route("chair", "请公主出面", "召集各部", "补交原卷", "合署呈报")
    ];

    private static BanRoute Route(string id, params string[] steps) => new(id,
        [.. steps.Select((name, index) => Job($"ban-{id}-{index}", name, 35) with { EventOnly = true }),
            Job("ban-ending", "未完的冬赈案", 21) with { EventOnly = true }]);

    private static Focus Job(string id, string name, int days) => new(id, name, days * PolicyProgram.Day);

    public static Chamber Opening { get; } = BuildOpening();
    public static ImmutableDictionary<Speaker, Ballot> BaseVotes { get; } =
        Opening.Deputies.Values.Select(d => d.Voice).Distinct().ToImmutableDictionary(s => s,
            s => s == Swing || !s.Independent && s.Id is Reform or "liberal" or Labor ? Ballot.No : Ballot.Yes);

    public static ImmutableDictionary<Speaker, Ballot> RoutineVotes { get; } =
        BaseVotes.SetItem(Swing, Ballot.Yes).SetItem(new("liberal"), Ballot.Yes);

    private static District Region(string id, int start, int count, params string[] cities) =>
        new(id, [.. cities], [.. Enumerable.Range(start, count).Select(n => $"seat-{n:00}")]);

    public static ImmutableArray<District> Districts { get; } =
    [
        Region("capital", 1, 5, "洛维恩"), Region("dorlin", 6, 3, "铎林"),
        Region("west", 9, 4, "维廷根"), Region("port", 13, 2, "提登明德"),
        Region("plain", 15, 8, "白榆", "施泰因布吕克", "科恩费尔德", "魏登哈芬"),
        Region("upper", 23, 8, "基弗瑙", "希尔施富特", "米伦施泰因", "施瓦茨坦"),
        Region("north", 31, 7, "弗罗斯特托尔", "罗滕瓦尔", "艾森格拉特", "朗根塔尔"),
        Region("lower", 38, 7, "席尔夫布赫特", "萨尔茨里特", "魏桑德", "叙德代希")
    ];

    public static ImmutableDictionary<string, Council> CityCouncils { get; } = Districts.SelectMany(d => d.Cities)
        .ToImmutableDictionary(c => c, c =>
        {
            decimal backing = c switch { "白榆" => 61, "施泰因布吕克" => 48, "科恩费尔德" => 54, _ => 50 };
            return new Council(new Dictionary<string, decimal>
            {
                [Reform] = backing, [Rural] = 1m, ["cooperative"] = 3m, ["local"] = 96m - backing
            });
        });

    public static Slate ProposedList(Chamber house, District district, string version,
        params Nominee[] replacements)
    {
        var overrides = replacements.ToDictionary(n => n.Seat);
        if (overrides.Keys.Except(district.Seats).Any())
            throw new ArgumentException("Replacement seat lies outside the district.");
        return new(version, district.Id, [.. district.Seats.Select(seat => overrides.TryGetValue(seat, out var nominee)
            ? nominee : new Nominee(seat, house.Deputies[house.Roster.Seats[seat].MemberId!]))]);
    }

    private static Chamber BuildOpening()
    {
        string?[] blocs =
        [
            Reform, Reform, "liberal", Crown, "conservative",               // 01–05
            Reform, Crown, Labor,                                          // 06–08
            Reform, "liberal", "builder", Labor,                            // 09–12
            "liberal", Crown,                                             // 13–14
            Rural, Reform, Reform, Reform, "local", Crown, Crown, null,      // 15–22
            Reform, Reform, Reform, Reform, "local", Crown, "conservative", null,
            Reform, Reform, Reform, Crown, Crown, Crown, "conservative",
            Reform, Reform, "liberal", "local", Crown, Crown, null,          // 38–44
            Crown, Reform                                                 // 45–46
        ];
        var members = blocs.Select((party, n) =>
            new Deputy($"member-{n + 1:00}", party, n + 1 is 1 or 6 or 17 or 24 or 31 ? "audit" : party ?? "municipal"))
            .ToArray();
        var seats = members.Select((m, n) => new AssemblySeat($"seat-{n + 1:00}", (n + 1) switch
        {
            19 or 26 or 34 or 41 => SeatKind.Reserved,
            > 44 => SeatKind.NamedLife,
            _ => SeatKind.Ordinary
        }, m.Id));
        return new(new AssemblyRoster(seats), members,
        [
            new(Reform, PartyHistory.Represented, "chamber"),
            new("liberal", PartyHistory.Represented, "chamber"),
            new("local", PartyHistory.Represented, "chamber"),
            new(Crown, PartyHistory.Represented, "court"),
            new("conservative", PartyHistory.Represented, "court"),
            new("builder", PartyHistory.Represented, "court"),
            new(Labor, PartyHistory.Represented), new(Rural, PartyHistory.Represented),
            new("coalition-split", PartyHistory.Planned), new("merged", PartyHistory.Planned),
            new("imperial-party", PartyHistory.Planned), new("cooperative", PartyHistory.LocalOnly)
        ],
        [
            new("chamber", "reform-leader", ["audit"]),
            new("court", "court-leader", ["freight"])
        ]);
    }
}
