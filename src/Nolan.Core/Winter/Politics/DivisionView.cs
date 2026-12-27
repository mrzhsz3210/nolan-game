using System.Collections.Immutable;
using static Nolan.Core.Winter.Politics.WinterPoliticsData;

namespace Nolan.Core.Winter.Politics;

public sealed record DivisionView(string Rule, string Outcome, int Eligible, int Needed, int Present, bool CanCast);

/// <summary>任意票数组合只检验表决程序。沿用开场的在任名册，独立给每席一票，不改主案党籍和交涉。</summary>
public static partial class WinterCabinet
{
    private static readonly ImmutableArray<string> TrialMembers = [.. Opening.Deputies.Keys.Order(StringComparer.Ordinal)];
    private static readonly Chamber TrialChamber = new(Opening.Roster,
        TrialMembers.Select(id => new Deputy(id, null, "trial")), []);

    /// <summary>
    /// 回避试按本案离席，仍在任，不减少开议人数基数。弃权计入出席。
    /// CanCast 指这次原始票数是否允许决胜，投完后仍可切换方向反复比较。
    /// </summary>
    public static DivisionView Division(string motion, int yes, int no, int abstain, int recused, bool? casting)
    {
        const string id = "trial-reading";
        int incumbents = TrialChamber.Roster.IncumbentCount;
        if (motion is not ("ordinary" or "budget" or "amend"))
            return new("可选普通法案、年度预算或重大修宪。", "请先选择议题。", 0, 0, 0, false);
        var subject = motion switch
        {
            "amend" => Motion.Constitution,
            "budget" => Motion.AnnualBudget,
            _ => Motion.Ordinary
        };
        var meeting = new Legislature(TrialChamber, new(1028, 11, 10), 100m, ReturnPrices, CityCouncils.Keys)
            .File(id, "trial-text", subject).OpenRegular().Schedule(id);
        var act = meeting.Bills[id];
        int needed = TrialChamber.Roster.RequiredAttendance(act.Matter);
        if (yes < 0 || no < 0 || abstain < 0 || recused < 0 || (long)yes + no + abstain + recused > incumbents)
            return new($"四项人数都须为非负整数，合计不得超过 {incumbents}。",
                "请调整人数后再计票。", 0, needed, 0, false);

        int eligible = incumbents - recused;
        int present = yes + no + abstain;
        // 前几位离席回避，剩余名单中只登记实际出席者。每次重新分配，不保存试投结果。
        var attending = TrialMembers.Skip(recused).Take(present).ToArray();
        var votes = new Dictionary<Speaker, Ballot>();
        for (int i = 0; i < attending.Length; i++)
            votes.Add(new(attending[i], true), i < yes ? Ballot.Yes : i < yes + no ? Ballot.No : Ballot.Abstain);
        var recorded = meeting.Vote(id, attending, votes);
        bool canCast = recorded.Bills[id].Stage == ActStage.Tie;
        if (canCast && casting is bool support)
            recorded = recorded.BreakTie(id, support);

        var result = recorded.Bills[id];
        var ballot = result.Record.Single().Division;
        string basis = subject == Motion.Constitution ? $"法定 {TrialChamber.Roster.StatutorySeatCount} 席" :
            $"在任 {incumbents} 人";
        var rule = $"按{basis}过半开议，占 {act.AgendaPoints} 点议程。弃权计出席，回避试按离席，门槛不变。";
        var decision = ballot.Result switch
        {
            DivisionResult.NoQuorum => $"未能开议，还差 {needed - present} 人出席。",
            DivisionResult.AllAbstained => "全体弃权，无决胜票。",
            DivisionResult.Tie => "赞成、反对同票，等待皇帝决胜。",
            DivisionResult.Defeated => "议会否决。",
            DivisionResult.Accepted => "中央通过。",
            _ => throw new InvalidOperationException("Unexpected vote in a non-founding trial.")
        };
        var consequence = result.Stage switch
        {
            ActStage.LocalConsent => "仍须二十城中至少十四城批准，再呈请签署。",
            ActStage.BudgetPending => "年度预算未通过，排入下月常会补议。",
            ActStage.Defeated => "同案三个月后才可重提。",
            ActStage.Assent => "等待签署，尚未生效。",
            _ => ""
        };
        string cast = ballot.CastingVote switch { true => "皇帝决胜赞成，", false => "皇帝决胜反对，", _ => "" };
        return new(rule, cast + decision + consequence, eligible, needed, ballot.Attendance.PresentCount, canCast);
    }
}
