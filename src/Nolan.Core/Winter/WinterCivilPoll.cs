using System.Globalization;
using Nolan.Core.Assembly;
using Nolan.Core.Chance;
using Nolan.Core.Winter.Office;
using Nolan.Core.Winter.Politics;
using Division = Nolan.Core.Winter.Politics.Division;
using static Nolan.Core.Winter.Politics.WinterPoliticsData;

namespace Nolan.Core.Winter;

public enum CivilPosting { ExamOnly, NotYetAtWork, Acting, Regular }

public sealed record CivilPollView(CivilRoll Previous, CivilRoll Electorate, int Supporters,
    bool Working, decimal WorkerIncome, decimal CouncilSupport, DateOnly? Registered,
    Division EarlierBill, Division LaterBill);

/// <summary>
/// 白榆冬赈核账名单的独立换届对照。只改变维廷根一个岗位或本届选举制度。
/// 样本记录个人票向，不按职业分党。试排日期、名单、权重和票向均不写入正篇。
/// </summary>
public static class WinterCivilPoll
{
    private const string City = "维廷根", Worker = "worker", SlateId = "winter-review-west";
    private static readonly DateOnly Poll = Epoch.AddYears(4);
    private static readonly string[] ForList = [Reform, "liberal"];
    private static readonly Lazy<string[]> Examples = new(BuildExamples);

    public static string[] Comparisons() => [.. Examples.Value];

    public static CivilPollView Evaluate(CivilPosting posting, bool expanded = false, bool supportsReview = true)
    {
        if (!Enum.IsDefined(posting)) throw new ArgumentOutOfRangeException(nameof(posting));
        // 两名原任、一名货栈工人、三名其他在册居民。市议员候选人资格不随选民扩围变化。
        var preferences = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["clerk"] = Reform, ["inspector"] = Crown, [Worker] = supportsReview ? Reform : Crown,
            ["carrier"] = "local", ["teacher"] = Labor, ["farmer"] = Rural
        };
        var service = new CivilService(Epoch, preferences.Keys.Select(id =>
            new CivilCandidate(id, City, Epoch.AddYears(-5), id == Worker ? null : Epoch,
                Experienced: id == Worker, InExtendedElectorate: true)));
        foreach (string id in new[] { "clerk", "inspector" })
        {
            Require(service.Examine(id, City, true));
            Require(service.Appoint(id, City, true, new(Epoch, Epoch, false)));
        }
        var previous = service.RegisterElection(City)!;
        var lawDate = Epoch.AddYears(1);
        var law = WinterCabinet.Franchise(lawDate.DayNumber - Epoch.DayNumber, expanded ? "propose" : "old");
        if (law.Effective) Require(service.ExtendFranchise(lawDate, law.Passed));

        // 试案承认实务经历，考过与录用分别办理。元旦才到岗者也按当日在岗状态登记。
        var exam = Poll.AddMonths(-1);
        Require(service.Enact(new("experience", exam, true), ReformBasis.LawCompleted));
        service.AdvanceTo(exam);
        Require(service.Examine(Worker, City, true));
        if (posting != CivilPosting.ExamOnly)
        {
            var entry = posting == CivilPosting.NotYetAtWork ? Poll.AddDays(1) : Poll;
            Require(service.Appoint(Worker, City, true, new(entry, entry.AddMonths(1), posting == CivilPosting.Acting)));
        }
        service.AdvanceTo(previous.NextElection);
        var roll = service.RegisterElection(City)!;
        var votes = roll.Electors.Select(id => preferences[id]).ToArray();
        int backers = votes.Count(p => ForList.Contains(p));

        // 复用二十城同期改选。试算将维廷根上届构成中的 50 个百分点换成这份名册的实际票向。
        // 原有居民舆论、政府支持、经济与局势波动仍由 MunicipalPoll 处理，随机记录各轮相同。
        var draws = new ChanceSession(1028).Capture();
        var cities = new Dictionary<string, Council>(StringComparer.Ordinal);
        foreach (var place in PoliticalAtlas.Cities)
        {
            decimal Change(string faction) => place.Opinion.City == City
                ? .50m * (100m * votes.Count(v => v == faction) / votes.Length - place.Council.Shares[faction])
                : 0m;
            var local = MunicipalPoll.Count("winter-civil", place.Opinion, place.Council,
                [.. PoliticalAtlas.Tickets.Select(t => new LocalTicket(t.Id, t.Belief, t.Alignment, Change(t.Id)))],
                new(place.Support, place.Growth, false, false, law.Effective, false), draws);
            cities.Add(place.Opinion.City, local.Council);
            draws = local.Random;
        }

        // 本城议政党、自由党支持同一版四席名单。第 11 席改推具备本区资格的另一名院外居民。
        var district = Districts.Single(d => d.Cities.Contains(City));
        var resident = new Voter(false, true, false);
        Require(resident.CanServeInDistrict);
        var nominee = new Nominee("seat-11", new("winter-auditor", Reform, "audit"));
        var poll = new GeneralElection(previous.Poll, roll.Poll, Opening, Districts, cities)
            .Propose(ProposedList(Opening, district, SlateId, nominee)).Vote(City, SlateId, ForList);
        var earlier = Divide(poll.House, "winter-prior-audit");
        if (poll.Ready(SlateId)) poll = poll.Register(SlateId, roll.Poll.AddDays(1));
        var later = Divide(poll.House, "winter-next-audit");
        return new(previous, roll, backers, service.InOffice(Worker), service.FamilyIncome(Worker),
            cities[City].Supporting(ForList), poll.Registered.TryGetValue(district.Id, out var date) ? date : null,
            earlier, later);
    }

    private static Division Divide(Chamber house, string bill)
    {
        // 登记前后两份独立提案，党团和独立议员的表态保持相同。已经办完的表决绝不重投。
        var instructions = house.Deputies.Values.Select(d => d.Voice).Distinct().ToDictionary(s => s, s =>
            s == new Speaker("member-30", true) ? Ballot.Abstain :
            s == Swing || !s.Independent && ForList.Contains(s.Id) ? Ballot.Yes : Ballot.No);
        return house.Divide(bill, "register-review", AssemblyMatter.Ordinary, house.Deputies.Keys, instructions);
    }

    private static void Require(bool ok)
    {
        if (!ok) throw new InvalidOperationException("维廷根试排的资格或任用条件未满足。");
    }

    private static string[] BuildExamples()
    {
        var passed = Evaluate(CivilPosting.ExamOnly);
        var hired = Evaluate(CivilPosting.Regular);
        var acting = Evaluate(CivilPosting.Acting);
        var opposed = Evaluate(CivilPosting.Regular, supportsReview: false);
        var expanded = Evaluate(CivilPosting.Regular, expanded: true);
        static string Percent(decimal n) => n.ToString("0.##", CultureInfo.InvariantCulture) + "%";
        static string Result(CivilPollView v) => Percent(v.CouncilSupport) + (v.Registered.HasValue ? "，名单获准" : "，名单未过半");
        static string Votes(Division bill) => $"{bill.Yes} 赞成、{bill.No} 反对、{bill.Abstain} 弃权";
        return
        [
            $"考过就能互选吗？\n试排 1032 年维廷根换届。货栈工人只考过，仍由原来 {passed.Electorate.Electors.Length} 名官员互选。代任即使已领 {acting.WorkerIncome} 洛朗，仍无互选票。正式任用并到岗，才有第 {hired.Electorate.Officials.Length} 人参与。",
            $"同一个岗位，两种票向\n议政党和自由党支持白榆冬赈核账名单。只考过时，市议会支持率为 {Result(passed)}。工人正式到岗后，若他支持议政党，市议会支持率为 {Result(hired)}。改投御前派则为 {Result(opposed)}。",
            $"让在册居民也来投票\n三名官员的票向不动。扩权施行后，样本内 {expanded.Electorate.Electors.Length} 人有票，官员占 {Percent(100m * expanded.Electorate.OfficialShare!.Value)}。支持名单的两党在市议会合占 {Result(expanded)}。上届选民册仍是 {expanded.Previous.Electors.Length} 人。",
            $"名单过半，谁来表决？\n官员互选且工人支持议政党时，维廷根通过改推第 11 席的四人名单。正式登记前，原议员参加首案表决，{Votes(hired.EarlierBill)}。次日登记后，新议员参加另一案，{Votes(hired.LaterBill)}。首案原票保留。"
        ];
    }
}
