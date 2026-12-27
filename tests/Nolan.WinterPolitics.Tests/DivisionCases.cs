using Nolan.Core.Winter.Politics;
using static Nolan.Core.Winter.Politics.WinterCabinet;

internal static partial class Program
{
    private static void TrialAttendance()
    {
        var original = At(11, 10);
        var fewer = Division("ordinary", 12, 11, 0, 1, true);
        Check(fewer is { Eligible: 45, Needed: 24, Present: 23, CanCast: false } && fewer.Outcome.Contains("未能开议"));
        var possible = Division("ordinary", 12, 11, 1, 0, false);
        Check(possible is { Eligible: 46, Needed: 24, Present: 24, CanCast: false } && possible.Outcome.Contains("等待签署"));
        Check(possible == Division("ordinary", 12, 11, 1, 0, null));
        var no = Division("ordinary", 0, 0, 24, 22, false);
        Check(no is { Present: 24, CanCast: false, Eligible: 24 } && no.Outcome.Contains("全体弃权"));
        var silent = Division("ordinary", 0, 0, 23, 23, false);
        Check(silent.Outcome.Contains("未能开议") && silent.Needed == 24 && !silent.CanCast);
        var empty = Division("ordinary", 0, 0, 0, 46, null);
        Check(empty is { Present: 0, Eligible: 0, CanCast: false } && empty.Outcome.Contains("还差 24"));
        var one = Division("ordinary", 1, 0, 45, 0, null);
        Check(!one.CanCast && one.Outcome.Contains("中央通过"));
        Check(original == At(11, 10));
    }

    private static void TrialMotions()
    {
        var lost = Division("ordinary", 22, 24, 0, 0, null);
        Check(lost.Outcome.Contains("三个月") && lost.Rule.Contains("在任 46") && lost.Rule.Contains("占 1 点"));
        var failedBudget = Division("budget", 22, 24, 0, 0, null);
        Check(failedBudget.Outcome.Contains("补议") && !failedBudget.Outcome.Contains("三个月") &&
              failedBudget.Rule.Contains("占 3 点"));
        var absentBudget = Division("budget", 22, 0, 0, 24, true);
        Check(absentBudget.Outcome.Contains("未能开议") && absentBudget.Outcome.Contains("补议"));
        var abstainedBudget = Division("budget", 0, 0, 46, 0, false);
        Check(abstainedBudget.Outcome.Contains("全体弃权") && abstainedBudget.Outcome.Contains("补议"));
        var approved = Division("budget", 23, 22, 1, 0, false);
        Check(approved.Outcome.Contains("等待签署") && !approved.Outcome.Contains("决胜"));
        var local = Division("amend", 23, 22, 1, 0, null);
        Check(local.Outcome.Contains("十四城") && local.Rule.Contains("法定 46") && local.Rule.Contains("占 5 点"));
        var tie = Division("amend", 23, 23, 0, 0, null);
        Check(tie.CanCast && tie.Outcome.Contains("等待皇帝决胜") && !tie.Outcome.Contains("十四城"));
        var succeed = Division("amend", 23, 23, 0, 0, true);
        var fail = Division("amend", 23, 23, 0, 0, false);
        Check(succeed.CanCast && succeed.Outcome.Contains("决胜赞成") && succeed.Outcome.Contains("十四城"));
        Check(fail.CanCast && fail.Outcome.Contains("决胜反对") && fail.Outcome.Contains("议会否决"));
    }

    private static void TrialGrid()
    {
        foreach (var motion in new[] { "ordinary", "budget", "amend" })
        {
            for (int present = 0; present <= 46; present++)
            for (int yes = 0; yes <= present / 2; yes++)
            {
                var sim = Division(motion, yes, yes, present - 2 * yes, 46 - present, null);
                Check(sim.Eligible == present && sim.Needed == 24 && sim.Present == present);
                Check(sim.CanCast == (present >= 24 && yes > 0));
                Check(sim.CanCast == sim.Outcome.Contains("等待皇帝决胜"));
            }
        }
        foreach (var invalid in new[]
        {
            Division("ordinary", -1, 22, 23, 1, null), Division("budget", 23, 23, 0, 1, null),
            Division("ordinary", 0, int.MaxValue, int.MaxValue, int.MaxValue, true),
            Division("amend", 0, 23, -1, 0, null), Division("amend", 0, 1, 0, -1, null),
            Division("???", 23, 23, 0, 0, true)
        })
            Check(!invalid.CanCast && invalid.Present == 0 && invalid.Outcome.Contains("请"));
    }
}
