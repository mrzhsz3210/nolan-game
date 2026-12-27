using System.Collections.Immutable;
using System.Globalization;
using Nolan.Core.Chance;
using static Nolan.Core.Winter.Politics.WinterPoliticsData;

namespace Nolan.Core.Winter.Politics;

public static partial class WinterCabinet
{
    private sealed record CityReading(PoliticalAtlas.City Trial, CityOpinion Residents, int Loyalty,
        ImmutableArray<WinterPress.Reply> Feedback)
    {
        internal string Name => Residents.City;
    }

    private sealed record LocalBallot(Council After, string Text);

    /// <summary>
    /// 当日所知的二十城市情。viewer 用角色标识，未知角色只见已公开材料。
    /// poll 未指定时只读现任名册。official 与 expanded 各自重跑一届独立大选。
    /// support 只供有权查阅的御前资料或独立的年终试算。未送达的结果须留空。
    /// </summary>
    public static CityPoliticalView[] CityPolitics(int day, string visit, string print, string network, string release,
        string argument = "", string viewer = "public", string poll = "", string postcard = "",
        ElmSupportInput? support = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(day);
        if (poll is not ("" or "official" or "expanded"))
            throw new ArgumentException("Unknown election exercise.", nameof(poll));
        var today = Epoch.AddDays(day);
        var reports = WinterPress.Read(today, visit, print, network, release, argument, viewer) with { Postcard=postcard };
        bool crown = string.Equals(viewer, "Oswin", StringComparison.OrdinalIgnoreCase);
        var survey = ResidentSurvey.Read(day, crown ? support : null);
        var cities = PoliticalAtlas.Cities.Select(c => ReadCity(c, today, reports)).ToArray();
        var elections = poll.Length == 0 ? null : ElectionTrial(cities, poll == "expanded", survey);
        return cities.Select(city =>
        {
            var district = city.Trial.District;
            var account = reports.Account(city.Name, city.Feedback);
            var trial = elections?[city.Name];
            return new CityPoliticalView(city.Name, PoliticalAtlas.Label(district), district.Seats.Length,
                crown ? city.Loyalty : null, PoliticalAtlas.Distribution(city.Residents),
                PoliticalAtlas.Shares(city.Trial.Council), account.Contacts, account.Copies, account.Risk, account.Note,
                trial == null ? [] : PoliticalAtlas.Shares(trial.After), trial?.Text ?? "")
            {
                Support = crown ? survey[city.Name] : null
            };
        }).ToArray();
    }

    private static CityReading ReadCity(PoliticalAtlas.City city, DateOnly today, WinterPress press)
    {
        int months = Math.Min(12, (today.Year - Epoch.Year) * 12 + today.Month - 1);
        int loyalty = city.Loyalty;
        var notes = press.Feedback(city.Opinion.City, today);
        var residents = city.Opinion;
        var events = new List<OpinionEvent>();
        for (int month = 1; month <= months; month++)
        {
            loyalty = Math.Clamp(loyalty + city.Drift, 0, 100);
            var trend = city.Growth >= 0 ? PublicCurrent.Cooperative : PublicCurrent.Reform;
            events.Add(new($"month-{month}", Epoch.AddMonths(month), Dissemination.LifeAndPolicy,
                [new(PublicCurrent.Unaligned, trend, .05m)]));
        }
        // 以下记读者各自提出的既有主张。工时、工钱两组回信里都有主张地方核验及社会保障的人。
        // 不据此把作者或其著作归入任何一派，也不新增扇区。
        foreach (var letter in notes)
        {
            decimal local = (letter.Time + 2 * letter.Pay) / 40m;
            decimal benefits = (2 * letter.Time + letter.Pay) / 40m;
            events.Add(new(letter.Medium, letter.Date, Dissemination.Public,
                [new(PublicCurrent.Liberal, PublicCurrent.Municipal, local),
                 new(PublicCurrent.Parliament, PublicCurrent.Reform, benefits)]));
        }
        foreach (var change in events.OrderBy(e => e.Date))
            residents = residents.Observe(change);
        return new(city, residents, loyalty, notes);
    }

    private static Dictionary<string, LocalBallot> ElectionTrial(CityReading[] cities, bool expanded,
        IReadOnlyDictionary<string, MunicipalSupport> survey)
    {
        // 四年后同日的独立算例。仅检验选民名册变化，不预测主案的首届选举日和改革路径。
        var polling = FirstTrialPoll;
        Act? reform = expanded ? FranchiseProceedings(polling).Bills[LocalFranchise] : null;
        bool residentsVote = new Voter(false, true, false).CanElectCouncil(reform, polling);
        var draws = new ChanceSession(1028).Capture();
        var results = new Dictionary<string, Council>(StringComparer.Ordinal);
        var supporters = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (var city in cities)
        {
            var active = city.Feedback.Sum(r => r.Time + r.Pay);
            var campaign = new LocalCampaign(survey[city.Name].Percent, city.Trial.Growth, active >= 16,
                active > 0, residentsVote, false);
            var tickets = PoliticalAtlas.Tickets.Select(t => new LocalTicket(t.Id, t.Belief, t.Alignment,
                t.Id == Labor ? city.Feedback.Sum(r => r.Time) * .1m :
                t.Id == "local" ? city.Feedback.Sum(r => r.Pay) * .1m : 0m));
            var count = MunicipalPoll.Count("city-poll", city.Residents, city.Trial.Council, [.. tickets], campaign, draws);
            draws = count.Random;
            results.Add(city.Name, count.Council);
            supporters.Add(city.Name, NominationSupport(city));
        }

        var election = new GeneralElection(Epoch, polling, Opening, Districts, results);
        foreach (var district in Districts)
        {
            var version = "list-" + district.Id;
            var replacement = Nomination(district);
            election = election.Propose(ProposedList(election.House, district, version, replacement));
            foreach (var city in district.Cities)
                election = election.Vote(city, version, supporters[city]);
            if (election.Ready(version))
                election = election.Register(version, polling.AddDays(1));
        }
        if (election.Registered.Count == Districts.Length)
            election = election.Conclude((_, _) => "local");

        // 地方名单批准与中央盟约分开核对。只有核账这一项写进了该联盟的议约。
        var tested = election.House.ConfirmAlliance("trial-audit", "chamber", ["audit"]);
        int audit = tested.ConfirmedSeats("trial-audit");
        var board = new Dictionary<string, LocalBallot>(StringComparer.Ordinal);
        foreach (var city in cities)
        {
            var district = city.Trial.District;
            int approvals = election.ApprovedBy("list-" + district.Id);
            string name = residentsVote ? "扩大选举" : "官员互选";
            var share = results[city.Name].Supporting(supporters[city.Name]).ToString("0.####", CultureInfo.InvariantCulture);
            var slot = Nomination(district).Seat;
            var seat = election.House.Roster.Seats[slot];
            string change;
            if (election.Registered.ContainsKey(district.Id))
            {
                var current = election.House.Deputies[seat.MemberId!];
                string party = PoliticalAtlas.Tickets.Single(t => t.Id == current.Party).Name;
                change = $"登记后第 {slot[5..]} 席改由{party}出任。";
            }
            else
                change = "未达到名单门槛，原代表留任。";
            string report = $"{name}试演。本城 {share}% 赞成，{approvals}/{district.Cities.Length} 城通过同版名单。{change}" +
                $"中央盟约可代 {audit} 席承诺核账，冬赈仍须另议。";
            board.Add(city.Name, new(election.Councils[city.Name], report));
        }
        return board;
    }

    // 各区均只改推一名普通席代表。登记前沿用旧名册，具名席和保障席在此演练不动。
    private static Nominee Nomination(District district)
    {
        var slot = district.Id == "plain" ? "seat-22" : district.Seats[0];
        string party = district.Id switch
        {
            "north" => "builder", "capital" or "upper" or "lower" => "local", _ => Labor
        };
        return new(slot, new("trial-" + slot, party, "public-ledger"));
    }

    private static string[] NominationSupport(CityReading city)
    {
        // 预设各地对改推名单的谈判组合。地方当局是否愿意协调乡间代表，只改变本地同意名单的派别。
        List<string> yes = city.Trial.District.Id switch
        {
            "plain" => [Reform, Labor],
            "north" => [Crown, "builder", "local"],
            _ => [Reform, "liberal", "local", Labor]
        };
        if (city.Loyalty >= 70)
            yes.AddRange([Rural, "cooperative"]);
        return [.. yes];
    }
}
