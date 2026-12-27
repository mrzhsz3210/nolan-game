using Nolan.Core.Winter.Politics;

internal static partial class Program
{
    private static void Comparisons()
    {
        var lines = WinterCabinet.Comparisons();
        Check(lines.Length == 16 && lines.SequenceEqual(WinterCabinet.Comparisons()));
        Check(lines.All(s => s.Split('\n') is [{ Length: > 0 and < 30 }, { Length: > 30 and <= 115 }]));
        Check(lines[0].Contains("42 日") && lines[0].Contains("49 日"));
        Check(lines[1].Contains("十二月十日签署") && lines[1].Contains("十一月十日签署"));
        Check(lines[4].Contains("23 票赞成、22 票反对") && lines[4].Contains("22 票赞成、23 票反对"));
        Check(lines[6].Contains("再退一次要 80") && lines[9].Contains("175 日"));
        Check(lines[7].Contains("19 城表决") && lines[7].Contains("13 城赞成") && lines[7].Contains("第 14 城"));
        Check(lines[10].Contains("55 日") && lines[10].Contains("42.5 日"));
        Check(lines[11].Contains("还剩 2 点") && lines[11].Contains("1029 年 2 月 10 日"));
        Check(lines[12].Contains("12% 增至 17%") && lines[12].Contains("30.09%") && lines[12].Contains("33.03%"));
        Check(lines[13].Contains("仍在位") && lines[13].Contains("法定行政首脑") && lines[13].Contains("继承皇位"));
        Check(lines[13].Contains("设相修宪") && lines[13].Contains("14 城批准") && lines[13].Contains("次年生效后"));
        Check(lines[13].Contains("法院核验、议会登记") && lines[13].Contains("同刻继承皇位"));
        Check(lines[14].Contains("记为履约") && lines[14].Contains("记为失约"));
        Check(lines[15].Contains("6 政治点") && lines[15].Contains("24 比 22") && lines[15].Contains("19 比 27"));
        Check(lines[15].Contains("分党后仍有 17 票") && lines[15].Contains("5 点时不能调解"));
        if (Environment.GetEnvironmentVariable("NOLAN_PRINT_COMPARISONS") == "1")
            Console.WriteLine(string.Join("\n\n", lines));
    }

    private static readonly CabinetInput Case = new(0, true, true, true, true, 25, "b", "relief", "open", false,
        "yes", "sign", false, false);

    private static CabinetView At(int month, int day, CabinetInput? input = null, int year = 1028) =>
        WinterCabinet.Evaluate((input ?? Case) with
        {
            Day = new DateOnly(year, month, day).DayNumber - WinterPoliticsData.Epoch.DayNumber
        });

    private static void Calendar()
    {
        var fresh = Case with { OtherCosts = 0 };
        var opening = At(1, 1, fresh);
        Check(opening is { Authorized: false, Stress: 96, Points: 90, Prestige: 100 });
        Check(!At(1, 7).Authorized && At(1, 8) is { Authorized: true, Stress: 40 });
        Check(!At(2, 4).Works && At(2, 5) is { Works: true, Bank: false });
        Check(At(2, 12) is { Works: true, Bank: true });
        var bankFirst = fresh with { WorksFirst = false };
        Check(At(1, 29, bankFirst) is { Works: false, Bank: true });
        Check(!At(2, 15, bankFirst).Works && At(2, 16, bankFirst).Works);
        foreach (var order in new[] { fresh, bankFirst })
            Check(!At(2, 29, order).Golden && At(3, 1, order).Golden);
        Check(At(9, 1, fresh with { Decree = false }) is
            { Works: false, Bank: false, Golden: false, Authorized: false, Inspector: false, Stress: 96 });
        Check(At(1, 1, fresh with { Decree = false }, 1029) is { Funded: false, Vote: "pending", TaxEffective: false });
    }

    private static void CabinetDates()
    {
        Check(!At(3, 21).Inspector && At(3, 22).Inspector);
        Check(!At(4, 8).Academy && At(4, 9).Academy);
        var research = Case with { OversightFirst = false };
        Check(!At(3, 28, research).Academy && At(3, 29, research).Academy);
        Check(!At(12, 31, research).Inspector);
        Check(At(8, 31).Stress == 40 && At(9, 1).Stress == 32 && At(9, 1, Case with { Delegated = false }).Stress == 40);
        var coal = Case with { Emergency = true };
        Check(At(9, 30, coal) == At(9, 30));
        Check(At(10, 1, coal).First.Contains("煤荒") && At(10, 7, coal).Second == "暂停");
        Check(At(10, 1) is { FrozenFirst: null, FrozenSecond: null });
        Check(At(9, 30, coal with { MinuteOfDay = 1439 }) is { FrozenFirst: null, FrozenSecond: null });
        var freeze = At(10, 1, coal);
        Check(freeze.FrozenFirst is { Focus.Name: "冬运接济", CompletedDays: 30 } &&
            freeze.FrozenFirst.Focus.WorkMinutes == 56 * PolicyProgram.Day);
        Check(freeze.FrozenSecond is { Focus.Name: "来岁仓储", CompletedDays: 15 } &&
            freeze.FrozenSecond.Focus.WorkMinutes == 70 * PolicyProgram.Day);
        var lastMinute = At(10, 7, coal with { MinuteOfDay = 1439 });
        Check(lastMinute.FrozenFirst == freeze.FrozenFirst && lastMinute.FrozenSecond == freeze.FrozenSecond);
        Check(At(10, 8, coal) is { FrozenFirst: null, FrozenSecond: null });
        Check(At(10, 8, coal).First == At(10, 1).First && At(10, 8, coal).Second == At(10, 1).Second);
        Check(At(10, 8, coal).Points == At(10, 8).Points + .07m);
        Check(At(11, 1, coal).First.Contains("冬运") && At(11, 1).First.Contains("来岁"));
        Check(At(12, 15, coal).First == "空闲" && At(12, 15, coal).Second == "空闲");
    }

    private static void AgendaPressure()
    {
        var budget = Case with { Agenda = "budget" };
        var extra = Case with { Agenda = "extra" };
        Check(At(10, 1).AgendaLeft == 2 && At(10, 1, Case with { Tax = "old" }).AgendaLeft == 4);
        Check(At(11, 1, Case with { Agenda = "" }).AgendaLeft == 4);
        Check(At(11, 1).AgendaLeft == 2 && At(11, 1, budget).AgendaLeft == 1 && At(11, 1, extra).AgendaLeft == 1);
        Check(At(10, 31, extra).Points == At(10, 31).Points && At(11, 1, extra).Points == At(11, 1).Points - 12);
        Check(At(11, 9, extra).Vote == "pending" && At(11, 10, extra).Funded);
        Check(At(12, 1).AgendaLeft == 2 && At(12, 1, budget).AgendaLeft == 3 && At(12, 1, extra).AgendaLeft == 5);
        Check(!At(12, 9, budget).Funded && At(12, 10, budget).Funded);
        Check(At(12, 1, Case with { Deal = "" }).Vote == "pending");
    }

    private static void VoteMatrix()
    {
        Check(At(11, 9) is { Vote: "pending", Yes: 0, No: 0, Abstain: 0 });
        Check(At(11, 10, Case with { Tie = "" }) is { Vote: "tie", Yes: 23, No: 23, Abstain: 0 });
        Check(At(11, 10, Case with { Tie = "no" }) is { Vote: "rejected", Yes: 23, No: 23, Funded: false });
        Check(At(11, 10, Case with { Assent = "" }) is { Vote: "passed", Funded: false, PromiseKept: false });
        Check(At(11, 10) is { Vote: "signed", Funded: true, PromiseKept: true, Prestige: 95, Yes: 23, No: 23 });
        Check(At(11, 10, Case with { Deal = "favor" }) is { Vote: "signed", Funded: true, PromiseKept: false });
        Check(At(11, 10, Case with { Deal = "none" }) is { Vote: "rejected", Yes: 22, No: 24, Funded: false });
        Check(At(11, 10, Case with { Deal = "talk" }) is { Vote: "rejected", Yes: 22, No: 24 });
        Check(At(11, 10, Case with { Deal = "talk", Persuaded = true }) is { Vote: "signed", Yes: 23, No: 23 });
    }

    private static void OverNewYear()
    {
        foreach (var agenda in new[] { "relief", "budget", "extra" })
        {
            var returned = Case with { Agenda = agenda, Assent = "return" };
            bool late = agenda == "budget";
            Check(At(late ? 12 : 11, 10, returned) is { Vote: "returned", Funded: false, Prestige: 90 });
            int month = late ? 1 : 12, year = late ? 1029 : 1028;
            Check(At(month, 1, returned, year).AgendaLeft == (agenda == "relief" ? 1 : 4));
            Check(At(month, 4, returned, year) is { Vote: "returned", Funded: false, PromiseKept: false });
            Check(At(month, 5, returned, year) is { Vote: "tie", Funded: false, Yes: 23, No: 23, PromiseKept: false });
            var signed = returned with { ReviewTie = "yes", ReviewAssent = "sign" };
            Check(At(month, 5, signed, year) is { Vote: "signed", Funded: true, Yes: 23, No: 23, PromiseKept: true });
            Check(!At(12, 31, returned).TaxEffective && At(1, 1, returned, 1029).TaxEffective);
            Check(At(2, 1, signed, 1029) is { Vote: "signed", Prestige: 90, AgendaLeft: 5 });
        }
        Check(!At(1, 1, Case with { Tax = "old" }, 1029).TaxEffective);
        Check(!At(1, 1, Case with { Tax = "" }, 1029).TaxEffective);
    }

    private static void ReviewChoices()
    {
        foreach (string agenda in new[] { "relief", "extra", "budget" })
        foreach (string deal in new[] { "open", "talk", "favor" })
        {
            var returned = Case with { Agenda = agenda, Deal = deal, Persuaded = true, Assent = "return" };
            bool late = agenda == "budget";
            var hearing = late ? new DateOnly(1029, 1, 5) : new DateOnly(1028, 12, 5);
            var follow = hearing.AddMonths(1);
            var revised = returned with { ReviewTie = "yes" };
            var signed = revised with { ReviewAssent = "sign" };
            var repeat = revised with { ReviewAssent = "return" };
            var rejected = returned with { ReviewTie = "no", ReviewAssent = "return" };
            CabinetView Inspect(CabinetInput selection, DateOnly? when = null)
            {
                DateOnly date = when ?? hearing;
                return At(date.Month, date.Day, selection, date.Year);
            }
            Check(Inspect(signed, hearing.AddDays(-1)) == Inspect(returned, hearing.AddDays(-1)));
            Check(Inspect(returned) is { Vote: "tie", Yes: 23, No: 23, Prestige: 90, Funded: false });
            Check(Inspect(returned with { ReviewAssent = "sign" }) == Inspect(returned));
            Check(Inspect(revised) is { Vote: "passed", Prestige: 90, Funded: false, PromiseKept: false });
            Check(Inspect(rejected) is { Vote: "rejected", Prestige: 90, Funded: false, PromiseKept: false });
            Check(Inspect(signed) is { Vote: "signed", Prestige: 90, Funded: true });
            Check(Inspect(signed).PromiseKept == (deal == "open"));
            Check(Inspect(repeat) is { Vote: "returned", Prestige: 80, Funded: false, PromiseKept: false });
            Check(Inspect(repeat).Points == Inspect(signed).Points);
            Check(Inspect(repeat, follow.AddDays(-4)) is { Vote: "returned", AgendaLeft: 4, Prestige: 80, TaxEffective: true });
            Check(Inspect(repeat, follow) is { Vote: "tie", Yes: 23, No: 23, Prestige: 80, Funded: false });
            var retry = returned with { ReviewTie = "yes,yes", ReviewAssent = "return,sign" };
            Check(Inspect(retry, follow.AddDays(-1)) == Inspect(repeat, follow.AddDays(-1)));
            Check(Inspect(retry, follow) is { Vote: "signed", Prestige: 80, Funded: true });
            Check(Inspect(retry, follow).PromiseKept == (deal == "open" && !late));
        }
    }

    private static void ReturnEscalation()
    {
        var returned = Case with
        {
            Assent = "return", ReviewTie = "yes,yes,yes,yes", ReviewAssent = "return,return,return,return"
        };
        Check(At(11, 10, returned) is { Vote: "returned", Prestige: 90 });
        Check(At(12, 5, returned) is { Vote: "returned", Prestige: 80 });
        Check(At(1, 5, returned, 1029) is { Vote: "returned", Prestige: 60, TaxEffective: true });
        Check(At(2, 5, returned, 1029) is { Vote: "returned", Prestige: 20 });
        Check(At(3, 4, returned, 1029) is { Vote: "returned", Funded: false, Prestige: 20 });
        Check(At(3, 5, returned, 1029) is { Vote: "signed", Funded: true, Prestige: 20, PromiseKept: false });
        Check(At(3, 5, returned with { ReviewTie = "yes,yes,yes" }, 1029) is { Vote: "tie", Funded: false });
        Check(At(3, 5, returned with { ReviewTie = "yes,yes,yes,no" }, 1029) is { Vote: "rejected", Funded: false });
        Check(At(3, 5, returned with { ReviewAssent = "return,return,return" }, 1029).Funded);
        var blocked = returned with { ReviewTie = "yes,,yes", ReviewAssent = "return,sign,sign" };
        Check(At(3, 5, blocked, 1029) is { Vote: "tie", Prestige: 80, Funded: false });
    }

    private static void CabinetEnumeration()
    {
        foreach (var agenda in new[] { "budget", "relief", "extra" })
        foreach (var trade in new[] { "open", "favor", "talk", "none" })
        foreach (var talk in new[] { false, true })
        foreach (var tie in new[] { "yes", "no" })
        foreach (var assent in new[] { "sign", "return" })
        foreach (var tax in new[] { "a", "b", "old" })
        foreach (var managed in new[] { false, true })
        {
            var input = Case with
            {
                Agenda = agenda, Deal = trade, Persuaded = talk, Tie = tie, Assent = assent,
                Tax = tax, Managed = managed, OtherCosts = 80, ReviewTie = "yes", ReviewAssent = "sign"
            };
            var actual = At(2, 1, input, 1029);
            bool guaranteed = trade is "open" or "favor" || trade == "talk" && talk;
            Check(actual.Funded == (guaranteed && tie == "yes"));
            Check(actual.Yes == (guaranteed ? 23 : 22) && actual.Yes + actual.No == 46);
            Check(actual.Prestige == (actual.Funded && assent == "return" ? 90 : 95));
            Check(actual.TaxEffective == (tax != "old") && actual.Points >= 0);
            Check(actual.PromiseKept == (trade == "open" && actual.Funded));
        }
    }
}
