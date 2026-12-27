using System.Collections.Immutable;
using Nolan.Core.Assembly;
using static Nolan.Core.Winter.Politics.WinterPoliticsData;

namespace Nolan.Core.Winter.Politics;

public sealed record CabinetSeat(int Number, string Name, string District, string Kind,
    string Party, string Conviction, string Vote, bool Confirmed);
public sealed record CabinetRoll(string Id, string Title, string Version, int Day, bool? Casting, string Outcome,
    CabinetSeat[] Seats);

/// <summary>保留本案各轮唱票时的结果。每次查阅重新生成可供界面排列的数组，不把保证来源交给公共档案。</summary>
internal sealed class CabinetJournal : IEquatable<CabinetJournal>
{
    internal static readonly CabinetJournal Empty = new([]);
    private readonly ImmutableArray<Reading> _rounds;
    private CabinetJournal(ImmutableArray<Reading> rounds) => _rounds = rounds;

    internal static CabinetJournal Record(IEnumerable<Act> bills)
    {
        var ordered = bills.SelectMany(a => a.Record).OrderBy(r => r.Date)
            .ThenBy(r => r.Division.CaseId == Previous ? 0 : 1)
            .ThenBy(r => r.Division.CaseId, StringComparer.Ordinal).ToImmutableArray();
        return ordered.IsEmpty ? Empty : new(ordered);
    }

    // 同一批输入独立重算仍是同一份议事录。只比较此处实际投影的字段和逐人记录。
    public bool Equals(CabinetJournal? other)
    {
        if (ReferenceEquals(this, other)) return true;
        if (other == null || _rounds.Length != other._rounds.Length) return false;
        for (int i = 0; i < _rounds.Length; i++)
        {
            var a = _rounds[i];
            var b = other._rounds[i];
            if (a.Date != b.Date || a.Division.CaseId != b.Division.CaseId || a.Division.Version != b.Division.Version ||
                a.Division.CastingVote != b.Division.CastingVote || a.Division.Result != b.Division.Result ||
                !a.Division.Votes.SequenceEqual(b.Division.Votes)) return false;
        }
        return true;
    }

    public override bool Equals(object? obj) => obj is CabinetJournal journal && Equals(journal);
    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var row in _rounds)
        {
            hash.Add(row.Date);
            hash.Add(row.Division.CaseId);
            hash.Add(row.Division.Version);
            hash.Add(row.Division.CastingVote);
            hash.Add(row.Division.Result);
            foreach (var vote in row.Division.Votes) hash.Add(vote);
        }
        return hash.ToHashCode();
    }

    internal CabinetRoll[] Read(TaxReference? pairedTax = null) =>
        [.. _rounds.Select(row => ToRoll(row, pairedTax))];

    internal static string TaxLabel(string version) => version switch
    {
        "a" => "甲案", "b" => "乙案",
        ['a', '-', _, _] => "甲案·修" + version[2..],
        ['b', '-', _, _] => "乙案·修" + version[2..],
        _ => throw new InvalidOperationException("Unknown tax text version.")
    };

    private static CabinetRoll ToRoll(Reading row, TaxReference? pairedTax)
    {
        var division = row.Division;
        string title = division.CaseId switch
        {
            Previous => "邮运账目公开案", Tax => "地方上缴税案", Budget => "1029 年度预算",
            Relief => "白榆冬赈追加案", "franchise" => "市议员选举权修订案",
            _ => throw new InvalidOperationException("No title for this parliamentary record.")
        };
        string version = division.CaseId == Tax ? TaxLabel(division.Version) : division.Version switch
        {
            "postal-1" => "公开稿",
            "managed-1029" => "托管预算", "proposed-1029" => "御前预算",
            "register" => "原稿", "register-review" => "补登修正稿", "resident-roll" => "居民名册稿",
            _ => throw new InvalidOperationException("No label for this bill version.")
        };
        if (division.CaseId == Budget && pairedTax is { LawId: Tax })
            version += " / " + TaxLabel(pairedTax.Version);
        string outcome = division.Result switch
        {
            DivisionResult.Accepted => "通过", DivisionResult.Defeated => "否决", DivisionResult.Tie => "待决胜",
            DivisionResult.NoQuorum => "未达开议人数", DivisionResult.AllAbstained => "全体弃权",
            _ => throw new InvalidOperationException("Not an ordinary roll call.")
        };
        var votes = division.Votes.ToDictionary(v => v.MemberId, StringComparer.Ordinal);
        var seats = new CabinetSeat[Roster.Length];
        for (int i = 0; i < Roster.Length; i++)
        {
            var (member, profile) = Roster[i];
            votes.TryGetValue(member, out var vote);
            string mark = vote?.Choice switch
            {
                Ballot.Yes => "赞成", Ballot.No => "反对", Ballot.Abstain => "弃权", null => "缺席",
                _ => throw new InvalidOperationException("Invalid seat vote.")
            };
            seats[i] = profile with { Vote = mark, Confirmed = vote?.Confirmed == true };
        }
        return new(division.CaseId, title, version, row.Date.DayNumber - Epoch.DayNumber,
            division.CastingVote, outcome, seats);
    }

    // 首年不发生换届。试名只用于辨认同一人在不同轮次的公开表态，具名席另按开局名册。
    private static readonly ImmutableArray<string> Names =
    [
        "何塞尔", "路德维希·霍夫曼", "奥古斯特·布劳恩", "康拉德·齐默尔", "奥托·克莱因",
        "弗里茨·迈尔", "汉斯·克鲁格", "格蕾特·诺伊曼",
        "艾达·克劳斯", "保罗·林德", "埃里希·施泰因", "克拉拉·里希特",
        "彼得·科赫", "赫尔曼·波尔",
        "弗朗茨·沃尔夫", "海伦娜·维尔纳", "阿尔贝特·朗", "布鲁诺·施密特",
        "格奥尔格·费舍尔", "弗里德里希·贝格", "安娜·兰格", "约翰·费尔德",
        "露特·凯斯勒", "埃米尔·韦伯", "雅各布·布兰特", "西奥多·施耐德",
        "海因茨·布吕克", "尤利乌斯·福斯", "鲁道夫·施罗德", "海因里希·弗兰克",
        "玛丽·哈特曼", "阿诺德·贝克尔", "卡尔·施瓦茨", "汉娜·克雷默",
        "奥斯卡·莫泽尔", "维克多·莱曼", "马克斯·林德纳",
        "伊达·维特", "罗伯特·霍尔茨", "伯恩哈德·恩格尔", "莉塞·魏格尔",
        "马丁·卢茨", "奥尔加·莱因", "埃尔温·布施",
        "玛塔·格雷", "罗恩·柯尔"
    ];

    private static readonly ImmutableArray<(string Id, CabinetSeat Profile)> Roster =
        [.. Opening.Roster.Seats.Values.OrderBy(s => s.SeatId, StringComparer.Ordinal).Select(Profile)];

    internal static CabinetSeat SeatProfile(int number) => Roster[number - 1].Profile;

    private static (string, CabinetSeat) Profile(AssemblySeat seat, int index)
    {
        var deputy = Opening.Deputies[seat.MemberId!];
        var district = Districts.SingleOrDefault(d => d.Seats.Contains(seat.SeatId));
        string region = district == null ? "建国席" : PoliticalAtlas.Label(district);
        string kind = seat.Kind switch
        {
            SeatKind.NamedLife => "具名建国席", SeatKind.Reserved => "保障席", _ => "人口席"
        };
        string party = deputy.Party switch
        {
            null => "独立议员", "conservative" => "保守党",
            _ => PoliticalAtlas.Tickets.Single(t => t.Id == deputy.Party).Name
        };
        string conviction = deputy.Conviction switch
        {
            "audit" => "议会核账", Reform => "议会改革", "liberal" => "自由主义",
            Crown => "君主主义", "conservative" => "保守主义", Labor => "社会改良",
            "builder" => "国家建设", "municipal" or "local" => "诸城自治", Rural => "农户互助",
            _ => throw new InvalidOperationException("Unknown parliamentary conviction.")
        };
        return (deputy.Id, new(index + 1, Names[index], region, kind, party, conviction, "", false));
    }
}
