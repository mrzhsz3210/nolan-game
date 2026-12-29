using System.Text.Json;
using Nolan.Core.Finance;
using Nolan.Core.Winter.Economy;
using Nolan.Macro;
using static Nolan.Core.Finance.FinanceMode;
using static Nolan.Core.Finance.FinanceOrigin;
using static Nolan.Core.Finance.FinanceSeverity;
using static Nolan.Core.Finance.FinanceResponse;
using static ImperialBank.Clearing;

namespace ImperialBank;

internal static class Checks
{
    private static int passed;
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static JsonElement Json(object x) => JsonSerializer.SerializeToElement(x, Web);
    private static void Expect(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException("FAIL " + label);
        passed++;
    }

    private static void Refuse<T>(Action attempt, string label) where T : Exception
    {
        try { attempt(); }
        catch (T) { passed++; return; }
        throw new InvalidOperationException("Unexpected success: " + label);
    }

    internal static void Run()
    {
        Rules();
        AllBankCases();
        Handoff();
        Economics();
        SavedAndRestricted();
        Console.WriteLine($"PASS 帝国银行 {passed:N0} 项断言");
    }

    private static void Rules()
    {
        foreach (var mode in Enum.GetValues<FinanceMode>())
        {
            var f = FinanceParticipation.Unopened.Select(mode);
            Expect(f.RespondTo(RequiredStory, Major) == Takeover &&
                f.RespondTo(ScriptedFocus, Major) == Takeover, "mandatory choice");
            Expect(f.RespondTo(Market, Minor) == (mode == Manual ? Optional : Background), "small");
            Expect(f.RespondTo(Market, Moderate, false) == (mode == Manual ? Optional : Background), "local");
            Expect(f.RespondTo(Market, Moderate, true) == (mode == Manual ? Optional :
                mode == Guided ? PolicyChoice : Background), "national");
            Expect(f.RespondTo(Market, Major) == (mode == Managed ? Background : Takeover), "market");
            var effect = new FinanceSafeguards(.25m,.5m).Combine(f,
                [new(2,-3,4)], new(0,-6,2));
            Expect(effect == (mode == Managed ? new(.25m,-6.5m,2.5m) : new EconomicImpact(2,-9,6)), "supply");
        }
        var scarce = new BankDesk().Select(Manual).Register(Original("A", 2) with { Collateral = Wan })
            .Choose("A", RescuePriority.Depositors).Pay("A", 2 * Wan);
        var partial = scarce.Cases["A"];
        Expect(partial.Outstanding == 14 * Wan && partial.AuthorizedFacility == Wan &&
            partial.Collateral == 0 && partial.Bank.OfficialLoan == Wan, "collateral");
        var transfer = BankLedger.Clear(Correspondent, partial.Bank, 5 * Wan, false);
        var bank = transfer.Receiver.RepayFromDeposit(5 * Wan, 0);
        Expect(!bank.Ready && bank.Cash == 5 * Wan, "partial repayment");
        Refuse<InvalidOperationException>(() => bank.RepayAssistance(Wan), "early redemption");
        Refuse<InvalidOperationException>(() => bank.Assist(0, 0, partial.Outstanding), "unfunded full withdrawal");
        Console.WriteLine("PASS 来源分流、时点、担保折限、部分回款与真实供给");
    }

    private static void AllBankCases()
    {
        int cases = 0, outcomes = 0;
        var services = new Dictionary<decimal, decimal>();
        foreach (var cap in new[] { 2, 15 })
        foreach (var mode in Enum.GetValues<FinanceMode>())
        {
            var open = new Campaign().Do(new("open", cap, (int)mode));
            for (int direction = 0; direction < 3; direction++)
            {
                if (mode == Managed) Verify(new("pay", direction));
                if (mode == Guided) { Verify(new("pay", direction, 0)); Verify(new("pay", direction, 1)); }
                if (mode == Manual)
                    for (int a = 0; a <= cap; a++) for (int b = 0; b <= cap; b++)
                        Verify(new("pay", direction, a, b));
            }

            void Verify(Order order)
            {
                cases++;
                var day = open.Do(order);
                var cash = day.Run!;
                var morning = day.Do(new("recover"));
                var result = morning.Settlement!;
                foreach (var id in Ids)
                {
                    var before = cash.Current.Cases[id];
                    var after = result.Cases[id];
                    var debt = mode == Manual ? (id == "A" ? order.B : order.C)!.Value * Wan :
                        mode == Guided && order.B == 1 && id == "B" ? 0 : cap * Wan;
                    Expect(before.Bank.OfficialLoan == debt && before.Bank.Cash == 0 &&
                        before.Outstanding == 15 * Wan - debt && !before.Bank.Ready, "today");
                    Expect(before.Bank.Capital == (id == "A" ? 10 : -15) * Wan &&
                        before.Bank.Deposits == 80 * Wan - debt, "assets");
                    Expect(after.Paid && after.Outstanding == 0 && after.Bank.Deposits == 65 * Wan &&
                        after.Bank.OfficialLoan == 0 && after.Bank.Cash == 10 * Wan, "clearing");
                    Expect(after.Bank.Capital == before.Bank.Capital && after.Bank.Ready == (id == "A") &&
                        after.Bank.RiskAssets == (id == "A" ? 65 : 40) * Wan, "exit conditions");
                    if (debt == 2 * Wan)
                    {
                        (int r, int w, int c) = order.A switch { 0 => (10,2,0), 1 => (2,10,0), _ => (7,0,5) };
                        Expect((before.ResidentsPaid, before.WagesPaid, before.BusinessPaid) ==
                            (r * Wan,w * Wan,c * Wan), "ordering");
                    }
                }
                Expect(result.Outside.Deposits + 2 * Demand == Correspondent.Deposits &&
                    result.Outside.Cash + 2 * Demand == Correspondent.Cash, "correspondent");
                var shop = morning.Shops!;
                Expect(shop.Frozen == cash.BlockedSales && shop.Sales == 794024.41m &&
                    shop.PriceGap == 0 && shop.Sales - shop.Frozen == shop.Funded, "frozen receipts");
                if (services.TryGetValue(shop.Frozen, out var verified))
                    Expect(shop.FollowingPay == verified, "same receipt");
                services[shop.Frozen] = shop.FollowingPay;
                foreach (var resolution in new[] { 0, 1 })
                {
                    var closed = morning.Do(new("resolve", resolution)).Do(new("follow"));
                    var next = closed.Exit!;
                    Expect(next.Owner.Ready && next.B.Closed == (resolution == 1) &&
                        next.Owner.Capital == (resolution == 0 ? 5 : 20) * Wan, "assumption");
                    Expect(next.B.Deposits + next.Outside.Deposits == 130 * Wan &&
                        closed.Months[^1].Month == 70 && closed.Months[^2].Month == 69, "continuity");
                    outcomes++;
                }
            }
        }
        Expect(services.Count == 11 && services[0] == 22527.47m && services[50_000] == 21230.07m &&
            services[100_000] == 19932.67m, "actual monthly payroll");
        var sorted = services.OrderBy(x => x.Key).Select(x => x.Value).ToArray();
        Expect(sorted.Zip(sorted.Skip(1)).All(pair => pair.First > pair.Second), "monotone order signal");
        Expect(cases == 813 && outcomes == 1626, "coverage");
        Console.WriteLine($"PASS {cases} 组两行兑付，{outcomes} 条接续，11 档截单与次月工资");
    }

    private static void Handoff()
    {
        foreach (int cap in new[] { 2, 15 })
        foreach (int draw in new[] { 0, 1, 2 })
        foreach (int choice in new[] { 0, 1, 2 })
        {
            var x = new Campaign().Do(new("open", cap, 2));
            var action = new Order("pay", choice, draw, draw);
            var quote = Json(Reports.Preview(x, action));
            Expect(x.Run == null && quote.GetProperty("borrowed").GetDecimal() == 2 * draw * Wan, "no posting");
            var before = x.Do(action);
            var changed = before.Do(new("reply", 1)).Do(new("delegate", 1)).Do(new("delegate", 0));
            Expect(changed.Stage == Phase.Receipts && changed.Reply == 1 &&
                changed.Run!.Current.Cases["A"].Priority == (RescuePriority)choice, "direction unchanged");
            Expect(changed.Run!.Borrowed == cap * 2 * Wan && changed.Run.Delegated("B") == (cap-draw) * Wan &&
                before.Run!.Borrowed == draw * 2 * Wan, "delta only");
            Refuse<InvalidOperationException>(() => changed.Do(action), "second payment");
            Refuse<InvalidOperationException>(() => changed.Do(new("delegate",2)), "upgrade");
            Refuse<InvalidOperationException>(() => changed.Do(new("open",15,2)), "reopen");
            var recovered = changed.Do(new("recover"));
            Refuse<InvalidOperationException>(() => recovered.Do(new("recover")), "second transfer");
            Refuse<InvalidOperationException>(() => recovered.Do(new("reply",0)), "retrospective reply");
            var archive = recovered.Do(new("resolve",1)).Do(new("follow"));
            Refuse<InvalidOperationException>(() => archive.Do(new("resolve",0)), "second successor");
            Refuse<InvalidOperationException>(() => archive.Do(new("follow")), "double October");
        }
        var waiting = new Campaign().Do(new("open",2,2));
        Refuse<InvalidOperationException>(() => waiting.Do(new("pay",1,3,2)), "unauthorized");
        Refuse<InvalidOperationException>(() => waiting.Do(new("pay",9,1,1)), "invalid priority");
        var lower = waiting.Do(new("delegate",0));
        Expect(lower.Stage == Phase.Counter && lower.Run == null, "no skip");
        Refuse<InvalidOperationException>(() => lower.Do(new("pay",1,1,1)), "no manual");
        Refuse<InvalidOperationException>(() => lower.Do(new("month")), "no fast-forward");
        Console.WriteLine("PASS 不同批文下的移交、复函、降档及重复受理防护");
    }
    private static void Economics()
    {
        int count = 0;
        foreach (var mode in Enum.GetValues<FinanceMode>())
        {
            var open = new Campaign().Do(new("open", 0, (int)mode));
            if (mode == Managed) Verify(new("plan"));
            foreach (int rate in new[] { -1,0,1 })
            {
                if (mode == Guided)
                    for (int d = 0; d < 4; d++) Verify(new("plan", d, null, rate));
                if (mode == Manual)
                    for (int a = 0; a <= 6; a++) for (int b = 0; b <= 6 - a; b++)
                        Verify(new("plan", a, b, rate));
            }
            void Verify(Order order)
            {
                var sep = open.Do(order);
                var oct = sep.Do(new("month"));
                var nov = oct.Do(new("month"));
                var dec = nov.Do(new("month"));
                var trial = new Empire(new(Story.Autumn, Policy.Wait, mode) { Draft = sep.Budget });
                var reference = trial.Through(trial.Open(), 32);
                foreach (var actual in new[] { sep, oct, nov, dec })
                {
                    reference = trial.Next(reference);
                    var m = actual.Months[^1];
                    Expect((m.Real,m.Treasury,m.Received,m.Spending,m.UnservedTons,m.Relief,m.At("铎林").TempDays) ==
                        (reference.Real,reference.Treasury,reference.Received,reference.Spending,
                         reference.UnservedTons,reference.Relief,reference.At("铎林").TempDays), "macro reference");
                }
                var note = sep.Contract!;
                (int issue,decimal charge) = order.C switch
                {
                    -1 => (90_000,412.50m), 1 => (120_000,650m), _ => (110_000,550m)
                };
                Expect(note.Accepted == issue && note.CashPrincipal == Refinancing.Due-issue &&
                    note.NewInterest == charge && note.OldInterest == 180 && note.Interest == 780,
                    "rate and prior contract");
                Expect(note.Cash == Refinancing.OpeningCash - 780 - note.CashPrincipal &&
                    dec.Contract!.Cash == note.Cash - (charge + 180) * 3, "cash and interest");
                Expect(dec.Months[^1].Optional == sep.Budget!.UpFront + oct.Months[^1].Relief.Claimed +
                    nov.Months[^1].Relief.Claimed && dec.Months[^1].Optional <= Empire.Envelope &&
                    oct.Months[^1].UnservedTons > 0, "no invented supply");
                if (mode != Manual)
                {
                    Expect(Json(Reports.Sovereign(sep)).GetProperty("local").ValueKind == JsonValueKind.Null,
                        "no local notification");
                    Refuse<InvalidOperationException>(() => sep.Do(new("local", 2)), "automatic only");
                }
                count++;
            }
        }
        Expect(count == 97, "all budgets");
        var start = new Campaign().Do(new("open", 0, 2));
        Refuse<InvalidOperationException>(() => start.Do(new("plan",6,1,0)), "overdraft");
        Refuse<InvalidOperationException>(() => start.Do(new("plan",3,2,2)), "rate limit");
        var normal = start.Do(new("plan",2,2,0));
        foreach (int number in new[] { 0,1,2,3 })
        {
            var local = normal.Do(new("local",number));
            var closed = local.Do(new("month")).Local!;
            Expect(closed.Item.Bank.OfficialLoan == number * Wan && closed.Item.Outstanding == (3-number) * Wan &&
                closed.Closed is { Ready:true, Cash:120000, OfficialLoan:0 }, "manual case retained");
            var silent = local.Do(new("delegate",0));
            Expect(silent.Local!.Item.Bank.OfficialLoan == 30_000 &&
                Json(Reports.Sovereign(silent)).GetProperty("local").ValueKind == JsonValueKind.Null,
                "non-interrupting transfer");
            Refuse<InvalidOperationException>(() => local.Do(new("local",1)), "second local instruction");
        }
        Console.WriteLine($"PASS {count} 组常月安排与原始宏观模型逐月对照、票据计息和可选清算");
    }

    private static void SavedAndRestricted()
    {
        string folder = Path.Combine(AppContext.BaseDirectory,"checks",Guid.NewGuid().ToString("N"));
        var session = new Session(folder);
        string key = session.Master;
        JsonElement Query(string? target = null) => Json(session.Query(target ?? key));
        string Stamp() => Query().GetProperty("version").GetString()!;
        void Sign(Order order) => session.Handle(key, new(Stamp(),order), false);
        Sign(new("save",1));
        Sign(new("open",15,2));
        var original = new Request(Stamp(),new("pay",2,2,2));
        session.Handle(key,original,false);
        Refuse<Stale>(() => session.Handle(key,original,false), "double click");
        var links = Query().GetProperty("links");
        string Role(string id) => links.GetProperty(id).GetString()!.Trim('/');
        string office = Role("Office"), union = Role("Union"), household = Role("Household");
        foreach (string target in new[] { office, union, household })
        {
            var view = Query(target);
            Expect(!view.TryGetProperty("state",out _) && !view.TryGetProperty("links",out _) &&
                !view.TryGetProperty("slots",out _) && !view.ToString().Contains("officialLoan"),"role isolation");
            Refuse<Denied>(() => session.Handle(target,new(Stamp(),new("recover")),false), "role action");
            Refuse<Denied>(() => session.Handle(target,new(Stamp(),new("delegate",0)),true),"role preview");
        }
        Refuse<Denied>(() => session.Handle(key,new(Stamp(),new("reply",1)),false),"sovereign cannot answer");
        Expect(Query(household).GetProperty("letter").GetProperty("received").GetDecimal() == 0 &&
            !Query(union).GetProperty("letter").TryGetProperty("rent",out _),"empty wage packet");
        for (int i=1; i<=131; i++)
        {
            var version = Query(office).GetProperty("version").GetString()!;
            session.Handle(office,new(version,new("reply",i%2)),false);
        }
        Expect(new FileInfo(Path.Combine(folder,"slot-0.json")).Length < 512, "bounded draft");
        Sign(new("save",2));
        Sign(new("delegate",0));
        Expect(Query(household).GetProperty("letter").GetProperty("received").GetDecimal() == 20,
            "observed paid balance");
        Sign(new("save",3));
        Sign(new("recover"));
        var receipt = Query().GetProperty("state");
        Expect(receipt.GetProperty("shops").GetProperty("report").ValueKind == JsonValueKind.Null &&
            !receipt.ToString().Contains("followingPay") && receipt.GetProperty("months").GetArrayLength()==69,
            "do not show October forecast");
        Sign(new("load",1));
        Expect(Query().GetProperty("state").GetProperty("stage").GetString()=="Cover","before first choice");
        Refuse<Denied>(() => session.Query(office),"stale letter");
        Sign(new("load",2));
        Expect(Query().GetProperty("state").GetProperty("mode").GetInt32()==2 &&
            Query().GetProperty("state").GetProperty("borrowed").GetDecimal()==40_000,"before transfer");
        Sign(new("load",3));
        Refuse<InvalidOperationException>(() => Sign(new("delegate",2)), "no promotion");
        session = new Session(folder);
        key = session.Master;
        Sign(new("load",3));
        Expect(Query().GetProperty("state").GetProperty("borrowed").GetDecimal()==300_000 &&
            Query().GetProperty("state").GetProperty("mode").GetInt32()==0,"persisted downgraded state");
        Sign(new("recover"));
        Sign(new("resolve",0));
        Sign(new("follow"));
        Expect(Query().GetProperty("state").GetProperty("months").GetArrayLength()==70,"first October");
        Console.WriteLine("PASS 本机存取、跨进程重建、131 次改答、过期凭据与角色投影");
    }
}
