namespace Nolan.Core.Winter.Politics;

/// <summary>同一委托内分别核对各项许可。Publish 只指另获同意的公开摘录。</summary>
public sealed record ElmMandate(bool Investigate = true, bool File = true, bool Attend = true,
    bool Publish = false, bool Named = true, bool Explained = false, bool FollowUp = false)
{
    public bool Allows(ElmUse use) => use switch
    {
        ElmUse.Investigate => Investigate,
        ElmUse.FileAtCity => File,
        ElmUse.Attend => Attend,
        ElmUse.PublishExtract => Publish,
        ElmUse.SubmitOpinion => Attend && Named,
        ElmUse.PublishHouseholdDetails or ElmUse.PoliticalEndorsement => false,
        _ => throw new ArgumentOutOfRangeException(nameof(use))
    };
}

public enum ElmUse
{
    Investigate, FileAtCity, Attend, PublishExtract, SubmitOpinion, PublishHouseholdDetails, PoliticalEndorsement
}

/// <summary>交给历史层核对。RequiresConfirmation 时仍是原意见，Fork 时须另存新历史。</summary>
public sealed record ElmSubmission(string Opinion, bool RequiresConfirmation, bool Fork, bool Reused);

public sealed record ElmHearingSeat(int Number, string MemberId, string Name, string Party, string District,
    string Kind, string Status, string Vote, bool Changed);

/// <summary>单独一篇截至当前时刻所见的情况。场外会场应另查 Hall，不得把它写入人物收到的报告。</summary>
public sealed record ElmHearingView
{
    public int Phase { get; internal init; }
    public string Stage { get; internal init; } = "";
    public DateTime When { get; internal init; }
    public int Sitting { get; internal init; }
    public string Chair => "克拉拉·福格尔";
    public string Notice { get; internal init; } = "";
    public bool InSession => Sitting > 0;
    public bool Locked { get; internal init; }
    public bool Daily { get; internal init; }
    public bool Pending { get; internal init; }
    public bool Signed { get; internal init; }
    public bool Invoked { get; internal init; }
    public bool Objected { get; internal init; }
    public bool Ruled { get; internal init; }
    public bool ReadAloud { get; internal init; }
    public bool Announced { get; internal init; }
    public bool Received { get; internal init; }
    public bool KnowsPrivate { get; internal init; }
    public bool CanSubmit { get; internal init; }
    public bool CanReconsider { get; internal init; }
    public bool CanPublish { get; internal init; }
    public bool Explained { get; internal init; }
    public bool FollowUp { get; internal init; }
    public string Opinion { get; internal init; } = "";
    public bool? CourtWin { get; internal init; }
    public int Statutory { get; internal init; }
    public int Incumbent { get; internal init; }
    public int Present { get; internal init; }
    public int Needed { get; internal init; }
    public bool Quorum { get; internal init; }
    public int Abstain { get; internal init; }
    public int Court { get; internal init; }
    public int House { get; internal init; }
    public int FinalCourt { get; internal init; }
    public int FinalHouse { get; internal init; }
    public ElmHearingSeat[] Seats { get; internal init; } = [];
    public string SubmittedIn { get; internal init; } = "";
    public DateTime? SignedAt => Signed ? ElmHearing.At(6) : null;
    public DateTime? ReadAt => ReadAloud ? ElmHearing.At(11) : null;
    public DateTime? AnnouncedAt => Announced ? ElmHearing.At(12) : null;
    public DateTime? ReceivedAt => Received ? ElmHearing.At(13) : null;
}

public static partial class ElmHearing
{
    // 月日来自听证试排，分段钟点只为切片的读档和到件顺序服务。
    private static readonly (string Id, DateTime Time, int Session)[] Schedule =
    [
        ("prepare",   new(1035, 11, 2, 10,  0, 0), 0),
        ("first",     new(1035, 11, 3,  9,  0, 0), 1),
        ("second",    new(1035, 11, 4,  9,  0, 0), 2),
        ("private",   new(1035, 11, 5, 15,  0, 0), 0),
        ("proposals", new(1035, 11, 6,  9,  0, 0), 3),
        ("sign",      new(1035, 11, 6,  9, 20, 0), 3),
        ("sealed",    new(1035, 11, 6,  9, 25, 0), 3),
        ("count",     new(1035, 11, 6, 10,  0, 0), 3),
        ("invoke",    new(1035, 11, 6, 10, 10, 0), 3),
        ("object",    new(1035, 11, 6, 10, 15, 0), 3),
        ("ruling",    new(1035, 11, 6, 10, 25, 0), 3),
        ("read",      new(1035, 11, 6, 10, 30, 0), 3),
        ("announce",  new(1035, 11, 6, 10, 35, 0), 3),
        ("received",  new(1035, 11, 6, 17,  0, 0), 0)
    ];

    public static DateTime At(int phase) => phase >= 0 && phase < Schedule.Length
        ? Schedule[phase].Time : throw new ArgumentOutOfRangeException(nameof(phase));

    private static bool IsChapter(string viewer) => viewer is "Oswin" or "Ilena" or "Karla" or "Celestin" or "Mathilde";

    private static void CheckOpinion(string value)
    {
        if (value is not ("" or "court" or "house"))
            throw new ArgumentException("未知办理意见。", nameof(value));
    }

    /// <summary>已有书面意见由历史层原样沿用，不再收一份。只有本人篇章可以申请改选并建立分支。</summary>
    public static ElmSubmission Submit(string viewer, string choice, string previous = "", bool confirm = false,
        bool byPlayer = true, ElmMandate? mandate = null, int phase = 5)
    {
        if (!IsChapter(viewer))
            throw new ArgumentException("须由游玩中的人物篇章提交。", nameof(viewer));
        CheckOpinion(previous);
        CheckOpinion(choice);
        if (phase != 5)
            throw new InvalidOperationException("只在收取意见时受理。");
        if (previous != "" && (viewer != "Celestin" || choice == previous || choice == ""))
            return new(previous, false, false, true);
        if (!byPlayer || choice == "" || !(mandate ?? new()).Allows(ElmUse.SubmitOpinion))
            throw new InvalidOperationException("须有出席许可和具名委任，由玩家亲自选择。");
        if (previous == "")
            return new(choice, false, false, false);
        return confirm ? new(choice, false, true, false) : new(previous, true, false, true);
    }

    /// <summary>检查修改准备事项的权限。休会期间不重新开放，闭幕后只能按决议办理后续。</summary>
    public static ElmMandate Prepare(ElmMandate current, ElmMandate proposed, int phase)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(proposed);
        _ = At(phase);
        if (phase == 0 && !proposed.FollowUp)
            return proposed;
        if (phase == 13 && proposed == (current with { FollowUp = true }))
            return proposed;
        throw new InvalidOperationException("听证开始后不能改动原有手续，闭幕后可补记回访。");
    }
}
