using static Nolan.Core.Winter.Politics.WinterPoliticsData;

namespace Nolan.Core.Winter.Politics;

public sealed record FranchiseView(string Description, bool Passed, bool Effective, int? EnactedDay, int? FirstElectionDay)
{
    public int AgendaLeft { get; init; } = 5;
    internal CabinetJournal Journal { get; init; } = CabinetJournal.Empty;
    public CabinetRoll[] Ballots => Journal.Read();
}

public static partial class WinterCabinet
{
    private const string LocalFranchise = "franchise";
    private static readonly DateOnly Prepared = Epoch.AddMonths(2);
    private static readonly DateOnly Invitation = Prepared.AddDays(4);
    private static readonly DateOnly SpringMeeting = Epoch.AddMonths(3);
    private static readonly DateOnly SpringVote = SpringMeeting.AddDays(9);
    private static readonly DateOnly FirstTrialPoll = Epoch.AddYears(4);

    /// <summary>仅演练一种立法幅度。开分支、提出修订、完成表决、法律生效与首次适用分别查询。</summary>
    public static FranchiseView Franchise(int day, string request)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(day);
        if (request is not ("" or "old" or "propose"))
            throw new ArgumentException("Unknown franchise bill.", nameof(request));
        var today = Epoch.AddDays(day);
        if (today < Prepared)
            return Current("各城市议员仍由合资格的在职官员互选。");
        if (today < Invitation)
            return Current("黄金年代已完成，正在准备改革。各城仍由官员互选。");
        if (request == "")
            return Current("已收到选举权提议，改革分支展开。未提交法案，官员互选照旧。");
        if (request == "old")
            return Current("保留官员互选。未提交修订案，居民的罢免资格不变。");

        var book = FranchiseProceedings(today);
        var act = book.Bills[LocalFranchise];
        if (act.Stage == ActStage.Filed)
            return Current("市议员选举权修订案已收件。拟让在册居民投票，待四月常会，现制不变。");
        if (act.Stage == ActStage.Scheduled)
            return Current($"四月常会占 {act.AgendaPoints} 点，4 月 10 日审议。尚未表决，仍由官员互选。")
                with { AgendaLeft = book.Session!.Left };

        var vote = act.Record.Single().Division;
        var voter = new Voter(false, true, false);
        bool effective = voter.CanElectCouncil(act, today);
        bool applies = voter.CanElectCouncil(act, FirstTrialPoll);
        string result = $"市议员选举权修订案 {vote.Yes} 赞成、{vote.No} 反对。";
        string status = !effective ? "已颁布，1029 年元旦起生效。届时扩大投票资格，参选条件不变。" :
            today < FirstTrialPoll ? "在册居民可投票，试排 1032 年元旦首次适用。参选与罢免条件不变。" :
            "本届起在册居民可投票。参选与罢免条件不变，中央名单仍须另行登记。";
        return new(result + status, vote.Result == DivisionResult.Accepted, effective,
            act.Signed?.DayNumber - Epoch.DayNumber, applies ? FirstTrialPoll.DayNumber - Epoch.DayNumber : null)
        {
            AgendaLeft = book.Session?.Left ?? 5,
            Journal = CabinetJournal.Record([act])
        };

        static FranchiseView Current(string text) => new(text, false, false, null, null);
    }

    // 两种选制的城市试演和春季议程使用同一版试行办法。首届日期、修法程序和选民范围均供试算。
    private static Legislature FranchiseProceedings(DateOnly through)
    {
        var book = new Legislature(Opening, Invitation, 100m, ReturnPrices)
            .File(LocalFranchise, "resident-roll", Motion.Franchise);
        if (through >= SpringMeeting)
            book = book.Advance(SpringMeeting).OpenRegular().Schedule(LocalFranchise);
        if (through >= SpringVote)
            book = book.Advance(SpringVote).Vote(LocalFranchise, Opening.Deputies.Keys, RoutineVotes)
                .Assent(LocalFranchise, effective: Epoch.AddYears(1));
        return book.Advance(through);
    }
}
