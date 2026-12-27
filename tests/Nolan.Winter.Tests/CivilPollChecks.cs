using Nolan.Core.Winter;
using Nolan.Core.Winter.Politics;

internal static class CivilPollChecks
{
    public static void Run()
    {
        static void Check(bool valid, string message)
        {
            if (!valid) throw new InvalidOperationException("维廷根换届对照 · " + message);
        }

        var passed = WinterCivilPoll.Evaluate(CivilPosting.ExamOnly);
        var late = WinterCivilPoll.Evaluate(CivilPosting.NotYetAtWork);
        var acting = WinterCivilPoll.Evaluate(CivilPosting.Acting);
        var hired = WinterCivilPoll.Evaluate(CivilPosting.Regular);
        var opposed = WinterCivilPoll.Evaluate(CivilPosting.Regular, supportsReview: false);
        var expanded = WinterCivilPoll.Evaluate(CivilPosting.Regular, expanded: true);
        var resident = WinterCivilPoll.Evaluate(CivilPosting.ExamOnly, expanded: true);
        foreach (var v in new[] { passed, late, acting, hired, opposed, expanded, resident })
        {
            Check(v.Previous.Poll.AddYears(4) == v.Electorate.Poll && v.Previous.Officials.Length == 2 &&
                v.Previous.Electors.Length == 2 && !v.Previous.Electors.Contains("worker"), "改革改写了上届登记");
            Check((v.CouncilSupport > 50m) == v.Registered.HasValue, "市议会未按整版名单的过半门槛登记");
            Check(v.EarlierBill.CaseId != v.LaterBill.CaseId && v.EarlierBill.Votes.Length == 46 &&
                v.LaterBill.Votes.Length == 46, "把两份提案合并，或变动了法定席数");
            Check(v.EarlierBill is { Yes: 22, No: 23, Abstain: 1, Result: DivisionResult.Defeated } &&
                v.EarlierBill.Votes.Any(x => x.MemberId == "member-11"), "名单登记前已经换人，或旧表决被覆盖");
        }
        Check(!passed.Working && !late.Working && passed.WorkerIncome == 0 && late.WorkerIncome == 0,
            "考试或尚待到岗的录用已经发薪");
        Check(acting.Working && acting.WorkerIncome == 10 && !acting.Electorate.Officials.Contains("worker"),
            "代任领取薪俸与互选资格没有分开");
        foreach (var v in new[] { passed, late, acting })
        {
            Check(v.Electorate.Electors.SequenceEqual(v.Previous.Electors) && v.Supporters == 1 &&
                v.CouncilSupport == passed.CouncilSupport && v.Registered == null &&
                v.LaterBill.Votes.SequenceEqual(v.EarlierBill.Votes), "缺少有效任职却改变了地方或中央开票");
        }
        Check(hired.Working && hired.WorkerIncome == 10 && hired.Electorate.Officials.Contains("worker") &&
            hired.Electorate.Electors.Length == 3 && hired.Supporters == 2 &&
            hired.Registered == hired.Electorate.Poll.AddDays(1), "当日正式到岗未影响改推名单");
        Check(hired.LaterBill is { Yes: 23, No: 22, Abstain: 1, Result: DivisionResult.Accepted } &&
            hired.LaterBill.Votes.Any(x => x.MemberId == "winter-auditor") &&
            !hired.LaterBill.Votes.Any(x => x.MemberId == "member-11"), "登记后未用新议员表决");
        Check(hired.Electorate.Electors.SequenceEqual(opposed.Electorate.Electors) &&
            opposed.Supporters == 1 && opposed.Registered == null && opposed.LaterBill.Result == DivisionResult.Defeated,
            "相同职位给同一个政党保送了席位");
        Check(hired.Electorate.Officials.SequenceEqual(expanded.Electorate.Officials) &&
            expanded.Electorate.Electors.Length == 6 && expanded.Electorate.OfficialShare == .5m &&
            expanded.Supporters == hired.Supporters && expanded.Registered == null, "扩权没有稀释在职官员的实际比例");
        Check(resident.Electorate.Electors.Contains("worker") && !resident.Electorate.Officials.Contains("worker") &&
            resident.CouncilSupport == expanded.CouncilSupport, "同一人同时按在册居民与官员重复投票");
        var pages = WinterCivilPoll.Comparisons();
        Check(pages.Length == 4 && pages.All(p => p.Split('\n') is [ { Length: > 0 and <= 20 }, { Length: > 0 and <= 150 } ]),
            "对照标题或正文超出阅读范围");
        pages[0] = "";
        Check(WinterCivilPoll.Comparisons()[0].Length != 0, "翻页污染下一次查看的内容");
    }
}
