using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Nolan.Core.Operations;

namespace Nolan.Core.Winter;

public enum Role { Oswin, Ilena, Karla, Celestin, Mathilde }
public static class WinterTime
{
    public const int Day = 1440;
    public static readonly DateOnly Epoch = new(1028, 1, 1);
    public static int Days(int md) => new DateOnly(1028 + md / 10000, md / 100 % 100, md % 100).DayNumber - Epoch.DayNumber;
    public static int At(int md, int hour = 0, int minute = 0) => Days(md) * Day + hour * 60 + minute;
    public static DateOnly Date(int minute) => Epoch.AddDays(minute / Day);
    public static string Short(int minute) => Date(minute).ToString("M 月 d 日");
    public static string Stamp(int minute) => $"{Date(minute):yyyy 年 M 月 d 日}  {minute / 60 % 24:00}:{minute % 60:00}";
    public static int NextMonth(int minute)
    {
        var date = Date(minute);
        return (new DateOnly(date.Year, date.Month, 1).AddMonths(1).DayNumber - Epoch.DayNumber) * Day;
    }
}

public sealed record Character(Role Id, string Name, string Full, string Position, string Motto, string Past,
    int Start, string Paper, string Painting);
public sealed record ReplySpec(string Id, string Label, string Note, string Receipt);
public sealed record SceneSpec(string Id, Role Role, int On, int Hour, string Channel, string Title, string Text,
    string Painting, ImmutableArray<ReplySpec> Choices)
{
    [JsonIgnore] public int When => WinterTime.At(On, Hour);
}
public sealed record StreetCard(string Key,string Name,string Picture,string Places,
    string VisitorTitle,string Visitor,string ResidentTitle,string Resident);
public sealed record PastScene(string Date,string Title,string Text,string Picture);
public sealed record HearingScene(string Source,string Title,string Text,string Picture,string Reply);
public sealed record StreetEnding(string Title,string Text,string Picture,string Reply);
public sealed record WinterBook(string Edition, ImmutableArray<Character> People, ImmutableArray<SceneSpec> Scenes,
    ImmutableArray<PastScene> Prologue, ImmutableArray<PastScene> Afterword, ImmutableArray<PastScene> Interlude,
    ImmutableDictionary<string,string> Briefs, ImmutableArray<PastScene> Accession,
    ImmutableArray<StreetCard> Wards, ImmutableArray<PastScene> Amendment, ImmutableArray<PastScene> Legacy,
    ImmutableDictionary<string,StreetEnding> StreetEndings, ImmutableDictionary<string,HearingScene> Proceedings);

/// <summary>只读定义。接口依赖方向由内容层传入核心。当前只安装白榆试验包。</summary>
public sealed class WinterPack
{
    private readonly Dictionary<Role, ImmutableArray<SceneSpec>> _chapters;
    private readonly Dictionary<string, SceneSpec> _byId;
    public WinterBook Book { get; }
    internal OperationScenario Works { get; }
    public WinterPack(WinterBook book, OperationScenario works)
    {
        foreach (var pages in new[] {book.Prologue,book.Afterword,book.Interlude,book.Accession,book.Amendment,book.Legacy})
            if (pages.IsDefaultOrEmpty || pages.Any(s=>new[] {s.Picture,s.Date,s.Title,s.Text}.Any(string.IsNullOrWhiteSpace)))
                throw new InvalidDataException("序章或尾声资料不全。");
        if (book.Wards.IsDefaultOrEmpty || book.Wards.Length!=6 || book.Amendment.Length!=4 || book.Legacy.Length!=15 ||
            book.Wards.Select(w=>w.Key).Distinct().Count()!=6 || book.Wards.Any(w=>new[] {w.Key,w.Name,w.Picture,w.Places,
                w.VisitorTitle,w.Visitor,w.ResidentTitle,w.Resident}.Any(string.IsNullOrWhiteSpace)))
            throw new InvalidDataException("街区、设相草案或旧案场次不全。");
        string[] required=["petition","first","second","private","corridor","bills","paper","fold","ballot","invoke",
            "object","ruling","read","announce","received","court","reply","draft","signed","one","terms1","terms2","terms3",
            "terms4","final","authority","public","receipt","worker","visitor","sister","separation","compromise",
            "north","initiative","free","pressed","finally","ascend","common","negJosef","negWithdraw","negDismiss","negLast",
            "visit","post","apart","printed","circular","karlaNews","karlaLate","celestinNews","mathildeNews","cameo"];
        if(book.Proceedings==null || required.Any(key=>!book.Proceedings.ContainsKey(key)) || book.Proceedings.Values.Any(p=>
            p==null || new[]{p.Source,p.Title,p.Text,p.Picture,p.Reply}.Any(string.IsNullOrWhiteSpace)))
            throw new InvalidDataException("听证会或交卷叙事不全。");
        string[] endings=["none","return","hold","coin","freight","closed","witness","envelope","midnight","paid"];
        if(book.StreetEndings==null || book.StreetEndings.Count!=endings.Length ||
            endings.Any(id=>!book.StreetEndings.TryGetValue(id,out var leaf) || leaf==null ||
            new[]{leaf.Title,leaf.Text,leaf.Picture,leaf.Reply}.Any(string.IsNullOrWhiteSpace)))
            throw new InvalidDataException("白榆的年初短篇不全。");
        if (book.Briefs == null || book.Briefs.Any(t=>string.IsNullOrWhiteSpace(t.Key) || string.IsNullOrWhiteSpace(t.Value)))
            throw new InvalidDataException("树中札记不全。");
        if (book.Edition != "white-elm.winter.1" || book.People.Length != 5 ||
            !book.People.Select(x => x.Id).SequenceEqual(Enum.GetValues<Role>()))
            throw new InvalidDataException("试演包版本或人物顺序不符。");
        (Book, Works) = (book, works);
        _byId = book.Scenes.ToDictionary(x => x.Id, StringComparer.Ordinal);
        _chapters = book.Scenes.GroupBy(x => x.Role).ToDictionary(g => g.Key, g => g.ToImmutableArray());
        foreach (var who in book.People)
        {
            var time = WinterTime.At(who.Start);
            if (!_chapters.TryGetValue(who.Id, out var scenes) || scenes.Length == 0 || scenes[^1].On != 10101)
                throw new InvalidDataException($"缺少跨年收束 {who.Name}");
            foreach (var scene in scenes)
            {
                if (scene.When < time || scene.Hour is < 0 or > 23 || scene.Choices.Length is < 1 or > 4 ||
                    scene.Choices.Select(x => x.Id).Distinct().Count() != scene.Choices.Length ||
                    new[] { scene.Id, scene.Title, scene.Text, scene.Channel }.Any(string.IsNullOrWhiteSpace) ||
                    scene.Choices.Any(c => new[] { c.Id, c.Label, c.Note, c.Receipt }.Any(string.IsNullOrWhiteSpace)))
                    throw new InvalidDataException($"剧本有误 {scene.Id}");
                time = scene.When;
            }
        }
    }

    public ImmutableArray<SceneSpec> For(Role role) => _chapters[role];
    public SceneSpec this[string key] => _byId[key];
    public Character Person(Role role) => Book.People[(int)role];
}

public sealed record Reading(string Scene, int When, string Source, string Title, string Text, string Illustration,
    string Decision, string Receipt, string Subject);
public sealed record Answer(string Scene, string Choice, int At, bool Won = false, Reading? Record = null, int Revision = 0);
public sealed record ReportSection(string Author,string Heading,string Text);
public sealed record Dispatch(int At, string Heading, string Text, bool Annual = false, bool Addendum = false)
{
    public ImmutableArray<ReportSection> Details { get; init; } = [];
}
public sealed record Chapter(Role Role, int Minute)
{
    public int Index { get; init; }
    public string? Pending { get; init; }
    public ImmutableArray<Answer> Orders { get; init; } = [];
    public ImmutableArray<Dispatch> Reports { get; init; } = [];
    public int DeliveredReports { get; init; }
    public bool Playing { get; init; }
    public int Speed { get; init; } = 4;
    public ulong? YardRoll { get; init; }
    public string DraftPlan { get; init; } = "b";
    public int DraftRevision { get; init; }
    // 既有整案选择不读分拆草案。未调节时由两部门各列一万。
    public int ReliefThousands {get;init;}=10;
    public string FinalTitle { get; init; } = "";
    public string FinalText { get; init; } = "";
    public int? ReviewedAt { get; init; }
    public bool PriorMeeting { get; init; }
    public bool Knows(string id) => Orders.Any(x => x.Scene == id);
}

/// <summary>一个档只指向一条历史。不将全局成就、界面偏好或其他档的主线记录装进本档。</summary>
public sealed record WinterSave(string Edition, string Id, string Name, string Notes, string? Parent, ulong Seed, int Origin)
{
    public ImmutableArray<Chapter> Finished { get; init; } = [];
    public Chapter? Active { get; init; }
    public ImmutableArray<Chapter> Revisit { get; init; } = [];
    public int Serial { get; init; }
    public int Revision { get; init; }
    public Chapter? Replaced { get; init; }
    public Chapter? StartingPoint { get; init; }
}
public sealed record DecisionLine(string Id, string Label, string Detail, bool Allowed, string Reason);
public sealed record SceneView(string Id, string Heading, string Title, string Body, string Picture, DecisionLine[] Choices);
public sealed record PanelLine(string Title, string Text, string Tag = "", Reading? Record = null);
public sealed record DetailPage(string Id, string Title, PanelLine[] Lines);
public sealed record CityView(string Name, int Residents, string Industry, string Treasury, string Comment);
public sealed record RollCall(int Yes, int No, int Abstain);
public sealed record PlayerView(Role Role, int Minute, int Speed, bool Playing, string Caption, string Status,
    string Message, string Next, string Artwork, SceneView? Scene, CityView[] Cities, DetailPage[] Sections,
    PanelLine[] Archive, Dispatch[] Reports, bool Offstage, bool Week, RollCall? Ballot)
{
    public int Stress {get;init;}
    public PressureLimit? Limit {get;init;}
}
public sealed record Ending(string Title, string Body);
public sealed record Turn(bool Accepted, string Feedback, ImmutableArray<WinterSave> Months)
{
    public static Turn Reject(string reason) => new(false, reason, []);
    public static Turn Ok(string feedback = "") => new(true, feedback, []);
}
