using static Nolan.Core.Winter.Economy.Academy;
using static Nolan.Core.Winter.Economy.WinterCalibration;

namespace Nolan.Core.Winter.Economy;

/// <summary>只读背景进度。Days 自开工算起，Percent 和 ResearchPercent 按百分数表示，金额单位为洛朗。</summary>
public sealed record TransitionWorksView(int ElapsedMinutes, decimal Days, decimal Percent,
    decimal Approved, decimal Paid, bool Open, decimal ResearchBudget, decimal ResearchCost,
    decimal ResearchPercent, bool ResearchDone, decimal Supplement)
{
    internal const decimal Requested = 2000;
    public Patron ResearchHost { get; init; }

    public string Summary
    {
        get
        {
            var stage = Open ? "已验收通车" : Percent == 100 ? "已交付待验" : "尚未通车";
            var research = ResearchDone ? "已结题" : $"进度{ResearchPercent:0.####}%";
            var extra = Supplement == 0 ? $"另请追加{Requested}洛朗，尚未获准。" : $"另获准追加{Supplement:0.##}洛朗。";
            return $"开工后{Days:0.####}日，铁路完成{Percent:0.####}%，{stage}，实付{Paid:0.##}/{Approved:0.##}洛朗。" +
                $"课题{research}，实付{ResearchCost:0.00}/{ResearchBudget:0.##}洛朗。" + extra;
        }
    }
}

public static partial class WinterMarket
{
    /// <summary>
    /// 第42章、算例三十八。以实际交接时刻为零，支持回看此前四十天。
    /// 仅按原有合同推算一条独立支线。交接后没有玩家指令，材料和人手照常到场，交付一日后依原约验收。
    /// </summary>
    public static TransitionWorksView TransitionWorks(int elapsedMinutes)
    {
        const int handover = 40 * DayMinutes;
        ArgumentOutOfRangeException.ThrowIfLessThan(elapsedMinutes, -handover);
        long target = (long)handover + elapsedMinutes;
        var rail = BridgeBid with { Id = "branch-rail", IndependentUse = true };
        var cost = rail.Start + rail.Delivery + rail.Acceptance;
        const decimal researchCash = 600;
        var budget = new BudgetPlan(new Dictionary<BudgetItem, Allocation>
        {
            [BudgetItem.Works] = new(cost.Central, cost.Central),
            [BudgetItem.Research] = new(researchCash, 0)
        }).Supplement(BudgetItem.Works, TransitionWorksView.Requested, approved: false);
        var office = new WorksOffice([BridgeCrew], new(new(cost.Central, budget.Lines[BudgetItem.Works].Approved),
            new(cost.Local, cost.Local))).Award(rail, authorized: true, localConsent: true);
        var school = new Academy([BridgeStudy], Patron.Emperor).Assign(0, BridgeStudy.Id);
        long? inspection = null;
        RecordPayments();
        Advance(Math.Min(handover, target));
        if (target >= handover)
        {
            // 只移交原有在研课题。原工程、已用预算、施工单位与应验日期均原样保留。
            school = school.Transfer(Patron.Princess);
            Advance(target);
        }

        var section = office.Sections[rail.Id];
        var works = budget.Lines[BudgetItem.Works];
        var research = budget.Lines[BudgetItem.Research];
        if (section.Paid != works.Spent + cost.Local - office.Funding.Local.Cash ||
            research.Spent != school.Ledger.Expense)
            throw new InvalidOperationException("工程与科研支出未配平。");
        return new(elapsedMinutes, target / (decimal)DayMinutes, section.Completed * 100 / rail.Work,
            works.Approved + cost.Local, section.Paid, office.UsableRoute([rail.Id]), research.Approved,
            research.Spent, school.Worked.GetValueOrDefault(BridgeStudy.Id) * 100m / BridgeStudy.Duration,
            school.Completed.ContainsKey(BridgeStudy.Id), works.Supplement)
        {
            ResearchHost = school.Completed.GetValueOrDefault(BridgeStudy.Id, school.Host(0))
        };

        void Advance(long until)
        {
            while (school.Minute < until)
            {
                long next = Math.Min(until, school.NextCompletion ?? until);
                var site = office.Sections[rail.Id];
                if (site.Phase == SitePhase.Underway)
                {
                    var speed = site.Reserved * (1 + school.Benefits.Construction);
                    long required = (long)decimal.Ceiling(site.RemainingNumerator / speed);
                    next = Math.Min(next, school.Minute + required);
                    office = office.Work(rail.Id, next - school.Minute, new(rail.Work, rail.Work, rail.Work),
                        school.Benefits);
                    if (office.Sections[rail.Id].Phase == SitePhase.AwaitingInspection)
                        inspection = next + DayMinutes;
                }
                else if (inspection is { } scheduled)
                {
                    next = Math.Min(next, scheduled);
                    if (next == scheduled)
                    {
                        office = office.Inspect(rail.Id, passed: true);
                        inspection = null;
                    }
                }
                school = school.AdvanceTo(next);
                RecordPayments();
            }
        }

        void RecordPayments()
        {
            // 按工地实际付款解占原预算，每次仅补记新增金额。研究院按实际分钟计费用。
            var worksLine = budget.Lines[BudgetItem.Works];
            decimal increment = cost.Central - office.Funding.Central.Cash - worksLine.Spent;
            if (increment > 0) budget = budget.Record(BudgetItem.Works, increment, increment);
            var studies = budget.Lines[BudgetItem.Research];
            school = school.Settle(studies.Remaining, researchCash - studies.Spent);
            decimal paid = school.Ledger.Paid - studies.Spent;
            if (paid > 0) budget = budget.Record(BudgetItem.Research, paid);
        }
    }
}
