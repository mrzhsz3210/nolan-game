using Nolan.Core.Winter.Politics;
using static Nolan.Core.Winter.Politics.WinterPoliticsData;

internal static partial class Program
{
    private static void CabinetMinutes()
    {
        var bank = Case with { WorksFirst = false };
        var before = At(2, 15, bank with { MinuteOfDay = 719 });
        var after = At(2, 15, bank with { MinuteOfDay = 720 });
        Check(before.Bank && !before.Works && before.First.Contains("27.9/28"));
        Check(after.Bank && after.Works && after.First == "空闲" && after.Second == "空闲");
        Check(!At(2, 29, bank with { MinuteOfDay = 1439 }).Golden && At(3, 1, bank).Golden);
        Check(!At(1, 7, bank with { MinuteOfDay = 1439 }).Authorized);
        Check(At(1, 8, bank).Authorized);
        Check(!At(4, 8, Case with { MinuteOfDay = 719 }).Academy && At(4, 8, Case with { MinuteOfDay = 720 }).Academy);
        Throws<ArgumentOutOfRangeException>(() => At(2, 15, bank with { MinuteOfDay = -1 }));
        Throws<ArgumentOutOfRangeException>(() => At(2, 15, bank with { MinuteOfDay = 1440 }));
    }

    private static void TalkCharges()
    {
        var talk = Case with { Deal = "talk", Persuaded = true };
        var none = talk with { Deal = "none" };
        Check(At(9, 30, talk) is { TalkPrice: 3m, SpentOnTalk: 0m });
        Check(At(10, 1, talk).PenaltyInfo.Contains("邮运案 1028/11/30 到期"));
        Check(At(11, 4, talk) is { TalkPrice: 3.06m, SpentOnTalk: 0m });
        Check(At(11, 5, talk with { Deal = "" }) is { TalkPrice: 3.06m, SpentOnTalk: 0m });
        foreach (string agenda in new[] { "budget", "relief", "extra" })
        foreach (bool won in new[] { true, false })
        {
            var paid = talk with { Agenda = agenda, Persuaded = won };
            var free = none with { Agenda = agenda };
            Check(At(11, 4, paid).Points == At(11, 4, free).Points);
            Check(At(11, 5, paid).Points == At(11, 5, free).Points - 3.06m);
            Check(At(11, 29, paid) is { SpentOnTalk: 3.06m, TalkPrice: 3.06m });
            Check(At(11, 30, paid) is { SpentOnTalk: 3.06m, TalkPrice: 3m });
            Check(At(12, 31, paid).Points == At(12, 31, free).Points - 3.06m);
        }
        var twice = talk with { Assent = "return", ReviewTie = "yes", ReviewAssent = "return" };
        var overlap = At(11, 10, twice);
        Check(overlap is { TalkPrice: 3.06m, SpentOnTalk: 3.06m, Prestige: 90 });
        Check(overlap.PenaltyInfo.Contains("邮运案") && overlap.PenaltyInfo.Contains("冬赈案 1029/1/9 到期"));
        Check(overlap.PenaltyInfo.Contains("+2%") && overlap.PenaltyInfo.Length <= 68);
        Check(!At(11, 30, twice).PenaltyInfo.Contains("邮运案") && At(11, 30, twice).TalkPrice == 3.06m);
        var reviewed = At(12, 5, twice);
        Check(reviewed is { TalkPrice: 3.12m, SpentOnTalk: 3.06m, Prestige: 80 });
        Check(reviewed.PenaltyInfo.Contains("+4%") && reviewed.PenaltyInfo.Contains("1029/2/3"));
        Check(reviewed.Points == At(12, 5, none).Points - 3.06m);
        Check(At(2, 2, twice, 1029).TalkPrice == 3.12m);
        Check(At(2, 3, twice, 1029) is { TalkPrice: 3m, SpentOnTalk: 3.06m, Prestige: 80 });
        Check(At(12, 31).SpentOnTalk == 0 && At(12, 31, none with { Deal = "favor" }).SpentOnTalk == 0);
    }

    private static void PublicPledge()
    {
        var rejected = Case with { Tie = "no" };
        Check(At(11, 4).PromiseInfo == "");
        var preview = At(11, 5, Case with { Deal = "" });
        Check(preview.PromiseInfo.Contains("第 22 席") && preview.PromiseInfo.Contains("1029/1/31"));
        Check(preview.PromiseInfo.Contains("即使议案被否") && preview.PromiseInfo.Contains(ReviewPromise.Consequences));
        Check(At(11, 5).PromiseInfo.Contains("待提交") && !At(11, 5).PromiseKept);
        Check(At(11, 10).PromiseInfo.Contains("11/10 已提交") && At(11, 10).PromiseKept);
        Check(At(11, 10, rejected).PromiseInfo.Contains("仍待履行"));
        Check(!At(1, 23, rejected, 1029).PromiseInfo.Contains("一周内"));
        Check(At(1, 24, rejected, 1029).PromiseInfo.Contains("一周内"));
        Check(At(1, 31, rejected, 1029).PromiseInfo.Contains("已记失约"));
        Check(!At(2, 1, rejected, 1029).PromiseKept);
        Check(At(2, 1, Case, 1029).PromiseKept && At(2, 1, Case, 1029).PromiseInfo.Contains("已提交"));
        Check(At(11, 10, Case with { Deal = "favor" }).PromiseInfo == "");
        var review = Case with { Assent = "return", ReviewTie = "yes", ReviewAssent = "sign" };
        Check(At(12, 4, review).PromiseInfo.Contains("待提交"));
        Check(At(12, 5, review).PromiseInfo.Contains("12/5 已提交"));
        Check(At(12, 5, review).PromiseInfo.Length <= 68 && At(11, 10, rejected).PromiseInfo.Length <= 68);
    }

    private static void PublicBallots()
    {
        Check(At(9, 30).Ballots.Length == 0);
        Check(At(10, 1).Ballots.Single().Id == Previous);
        Check(At(10, 9).Ballots.Length == 1);
        Check(At(10, 10, Case with { TaxPaired = false }).Ballots.All(b => b.Id != Tax));
        var october = At(10, 10).Ballots.Last();
        Check(october is { Id: Tax, Version: "乙案", Outcome: "通过", Casting: null });
        Check(october.Seats.Count(s => s.Vote == "赞成") == 27 && october.Seats.Count(s => s.Vote == "反对") == 19);
        Check(At(10, 10, Case with { TaxApproved = false }).Ballots.Last().Outcome == "否决");
        Check(At(11, 9).Ballots.Count(b => b.Id == Previous) == 2);
        Check(At(11, 9).Ballots.All(b => b.Id != WinterPoliticsData.Relief));
        var tie = At(11, 10, Case with { Tie = "" }).Ballots.Last();
        Check(tie is { Id: WinterPoliticsData.Relief, Casting: null, Outcome: "待决胜", Version: "补登修正稿" });
        Check(tie.Seats[21] is { Number: 22, District: "白榆平原联合区", Party: "独立议员", Confirmed: true, Vote: "赞成" });
        Check(tie.Seats[0] is { Number: 1, Party: "议政党", Confirmed: false, Vote: "反对" });
        Check(tie.Seats[44].Name == "玛塔·格雷" && tie.Seats[45].Name == "罗恩·柯尔");
        Check(tie.Seats.Count(s => s.Kind == "保障席") == 4 && tie.Seats.Count(s => s.Kind == "人口席") == 40);
        var noDeal = At(11, 10, Case with { Deal = "none" }).Ballots.Last();
        Check(noDeal is { Casting: null, Outcome: "否决" } && noDeal.Seats[21] is { Vote: "反对", Confirmed: false });
        var vote = Case with { Assent = "return", ReviewTie = "no" };
        var result = At(12, 5, vote);
        var book = result.Ballots;
        Check(book.Select(b => b.Id).SequenceEqual([Previous, Tax, Previous, WinterPoliticsData.Relief, Budget, WinterPoliticsData.Relief]));
        Check(book[3] is { Casting: true, Outcome: "通过" } && book[5] is { Casting: false, Outcome: "否决" });
        Check(book[3].Seats.SequenceEqual(book[5].Seats) && book[3].Day < book[5].Day);
        Check(book.All(b => b.Seats.Length == 46 && b.Seats.Select(s => s.Name).Distinct().Count() == 46));
        Check(book.All(b => b.Seats.Select(s => s.Number).SequenceEqual(Enumerable.Range(1, 46))));
        book[^1].Seats[21] = book[0].Seats[0];
        Check(result.Ballots[^1].Seats[21].Number == 22);
        Check(result == At(12, 5, vote) && result.GetHashCode() == At(12, 5, vote).GetHashCode());
    }

    private static void FranchiseSchedule()
    {
        FranchiseView Spring(int month, int day, int year = 1028, string request = "propose") =>
            WinterCabinet.Franchise(new DateOnly(year, month, day).DayNumber - Epoch.DayNumber, request);
        Check(!Spring(2, 29).Description.Contains("黄金年代"));
        Check(Spring(3, 1).Description.Contains("准备改革"));
        Check(Spring(3, 4) == Spring(3, 4, request: "old"));
        Check(Spring(3, 5, request: "").Description.Contains("分支展开"));
        Check(Spring(3, 5).Description.Contains("已收件"));
        Check(Spring(4, 1) is { AgendaLeft: 4, Passed: false, Effective: false, EnactedDay: null });
        Check(Spring(4, 9).Ballots.Length == 0);
        var enacted = Spring(4, 10);
        Check(enacted is { AgendaLeft: 4, Passed: true, Effective: false });
        Check(enacted.EnactedDay == new DateOnly(1028, 4, 10).DayNumber - Epoch.DayNumber);
        Check(enacted.FirstElectionDay == new DateOnly(1032, 1, 1).DayNumber - Epoch.DayNumber);
        Check(enacted.Ballots.Single() is { Id: "franchise", Outcome: "通过", Version: "居民名册稿" });
        Check(enacted.Ballots.Single().Seats.Count(s => s.Vote == "赞成") == 27);
        Check(Spring(5, 1).AgendaLeft == 5 && !Spring(12, 31).Effective);
        Check(Spring(1, 1, 1029) is { Passed: true, Effective: true });
        Check(Spring(1, 1, 1032).Description.Contains("本届起"));
        var old = Spring(1, 1, 1032, "old");
        Check(old is { Passed: false, Effective: false, EnactedDay: null, FirstElectionDay: null } && old.Ballots.Length == 0);
        Throws<ArgumentException>(() => WinterCabinet.Franchise(0, "grant"));
        Throws<ArgumentOutOfRangeException>(() => WinterCabinet.Franchise(-1, "old"));
    }
}
