using Nolan.Core.Assembly;

namespace Nolan.Core.Winter.Politics;

public static partial class ElmHearing
{
    /// <summary>
    /// 从一份有效意见和已走到的场次重建所见。未读到签收时点时即使载入旧历史也不预支结果。
    /// 以 Hall 读取会场，个人视角另查。回看不会改变办理意见或重复加入陈情方一票。
    /// </summary>
    public static ElmHearingView Read(string viewer, int phase, string opinion = "", string roster = "full",
        ElmMandate? mandate = null, string submittedIn = "")
    {
        var clock = At(phase);
        if (!IsChapter(viewer) && viewer != "Hall")
            throw new ArgumentException("未知听证视角。", nameof(viewer));
        if (submittedIn != "" && !IsChapter(submittedIn))
            throw new ArgumentException("提交篇章不符。", nameof(submittedIn));
        CheckOpinion(opinion);
        var authority = mandate ?? new();
        bool authorized = authority.Allows(ElmUse.SubmitOpinion);
        if (phase >= 6 && (opinion == "" || !authorized))
            throw new InvalidOperationException("须由玩家提交并核验具名委任，不能越过待签事件。");

        bool personal = viewer == "Celestin";
        bool privateTalk = phase >= 3 && viewer is "Oswin" or "Ilena";
        bool floor = viewer is "Hall" or "Ilena" or "Celestin";
        bool received = phase == 13;
        bool count = received || floor && phase >= 7;
        bool read = received || floor && phase >= 11;
        bool announced = received || floor && phase >= 12;
        bool pending = phase == 5 && opinion == "";
        bool reconsider = phase == 5 && personal && !pending && authorized;
        bool signed = phase >= 6;
        bool known = read || personal && (signed || reconsider);

        var bench = Convene(roster);
        var seats = Roll(bench, count);
        int court = seats.Count(s => s.Vote == "法院");
        int house = seats.Count(s => s.Vote == "议会");

        // 只按本次陈情处理办理方法。旧例裁定后才计预交意见，不进入皇帝决胜程序。
        int finalCourt = announced ? court + (opinion == "court" ? 1 : 0) : 0;
        int finalHouse = announced ? house + (opinion == "house" ? 1 : 0) : 0;
        return new ElmHearingView
        {
            Phase = phase, Stage = Schedule[phase].Id, When = clock, Sitting = Schedule[phase].Session,
            Notice = Notice(phase, floor, privateTalk, authorized, pending),
            Locked = phase is >= 1 and <= 12,
            Daily = phase is >= 1 and <= 12 && viewer is "Celestin" or "Mathilde",
            Pending = pending, Signed = signed,
            CanSubmit = pending && authorized && IsChapter(viewer), CanReconsider = reconsider,
            CanPublish = personal && authority.Allows(ElmUse.PublishExtract),
            Explained = personal && authority.Explained, FollowUp = personal && received && authority.FollowUp,
            KnowsPrivate = privateTalk, Invoked = count && phase >= 8, Objected = count && phase >= 9,
            Ruled = count && phase >= 10, ReadAloud = read, Announced = announced, Received = received,
            SubmittedIn = signed && known ? submittedIn : "", Opinion = known ? opinion : "",
            CourtWin = announced ? finalCourt > finalHouse : null,
            Statutory = bench.Roster.StatutorySeatCount, Incumbent = bench.Roster.IncumbentCount,
            Needed = bench.Roster.RequiredAttendance(AssemblyMatter.Ordinary),
            Present = bench.Attendance.PresentCount, Quorum = bench.Attendance.HasQuorum(AssemblyMatter.Ordinary),
            Court = court, House = house, Abstain = seats.Count(s => s.Vote == "弃权"),
            FinalCourt = finalCourt, FinalHouse = finalHouse, Seats = seats
        };
    }

    private static string Notice(int phase, bool floor, bool privateTalk, bool authorized, bool pending) => phase switch
    {
        0 => "会前核验委托和公开范围。",
        1 => "第一次会议，家属陈述与证人作证。",
        2 => "第二次会议，核对急报、发令记录与经手人陈述。",
        3 => privateTalk ? "休会，兄妹核对交卷条件。" : "休会，仅有递入议场的条件。",
        4 => "第三次会议，宣读两案，核验代为陈情委任。",
        5 when !authorized => "须先补齐具名委任与出席许可。",
        5 => pending ? "待交一份书面意见。" : "按本历史留存的意见办理。",
        6 => "书记官签收，尚未拆读。",
        >= 7 and <= 12 when !floor => "尚未收到复会结果。",
        7 => "已唱议员票，尚未拆读意见。",
        8 => "伊蕾娜援引建国宪法第四条之一和 1016 年陈情旧例。",
        9 => "御前代表提出权限异议。",
        10 => "主持人裁定，本次只议陈情的办理办法。",
        11 => "书记官宣读预交意见。",
        12 => "公布结果，陈情方意见计入一次。",
        _ => "复会结果已经送达御前。"
    };
}
