using Nolan.Core.Winter.Office;
using static Nolan.Core.Winter.Office.BridgeConference;

internal static partial class Program
{
    private static void BridgeTiming()
    {
        var talks = new BridgeConference();
        Check(talks.ChairAvailable == 0 && talks.RemainingPoints == 11);
        Check(!talks.Answer(Executive.Princess, "cities") && !talks.Present() && !talks.Authorize(true));
        talks.AdvanceTo(OpeningAt + Days(13));
        Check(talks.Completed("survey") == OpeningAt + Days(13) && talks.Completed("budget") == null);
        Check(talks.ChairAvailable == 1 && talks.RemainingPoints == 9);
        talks.AdvanceTo(OpeningAt + Days(20));
        Check(talks.Completed("budget") == talks.Minute && talks.ChairAvailable == 0 && talks.RemainingPoints == 8);
        talks.AdvanceTo(IssueAt - 1);
        Check(!talks.Waiting && talks.WorkMinutes == Days(1) - 1);
        talks.AdvanceTo(CompletionAt);
        Check(talks.Minute == IssueAt && talks.Waiting && talks.WorkMinutes == Days(1));
        var pending = talks.Fork();
        pending.AdvanceTo(CompletionAt + Days(10));
        Check(pending.Minute == IssueAt && pending.WorkMinutes == Days(1) && pending.RemainingPoints == 8);
        Check(!pending.Answer(Executive.Emperor, "finance") && !pending.Answer(Executive.Princess, "skip"));
        Check(pending.Answer(Executive.Princess, "finance") && !pending.Waiting && !pending.Present());
        var saved = pending.Fork();
        Check(!saved.Answer(Executive.Princess, "cities") && saved.Decision == "finance");
        Check(talks.Waiting && talks.Answer(Executive.Princess, "cities"));
        foreach (var trial in new[] { saved, talks })
        {
            trial.AdvanceTo(CompletionAt);
            Check(trial.WorkMinutes == Days(2) && trial.ChairAvailable == 1 && trial.RemainingPoints == 8);
            Check(trial.Status == OrderState.AwaitingDecision && trial.Completed(Topic) == CompletionAt);
            Check(!trial.Authorize(true) && trial.Present() && !trial.Present() && !trial.ReadyForWorks);
            Check(trial.CentralPaid == 0 && trial.DueAt == null && !trial.Transfer(60));
        }
        Check(talks.Report!.Attachments.Single() == "三城自报出资意向书");
        Check(saved.Report!.Attachments.Single() == "财政部三城预算并列表");
        Check(pending.Report == null && pending.ChairAvailable == 0 && pending.Minute == IssueAt);
    }

    private static void BridgeFunding()
    {
        var hearing = new BridgeConference();
        hearing.AdvanceTo(CompletionAt);
        Check(hearing.Answer(Executive.Princess, "cities"));
        hearing.AdvanceTo(CompletionAt);
        BridgeShare a = new("艾森格拉特", 15, true, true, 15),
            b = new("朗根塔尔", 10, true, true, 10), c = new("铎林", 15, true, true, 15);
        Check(!hearing.RegisterShares([a,b,c]) && hearing.Present());
        Check(!hearing.RegisterShares([a,c,c]) && !hearing.RegisterShares([a,b,b]) && !hearing.RegisterShares([a,c]));
        Check(!hearing.RegisterShares([a,b with { Consent = false },c]));
        foreach (var item in new[] { b with { Agreed = false, Paid = 0 }, b with { Consent = false, Paid = 0 } })
        {
            var hold = hearing.Fork();
            Check(hold.RegisterShares([a,item,c]) && !hold.Authorize(true) && !hold.ReadyForWorks);
            Check(!hold.RegisterShares([a,b,c]) && hold.Status == OrderState.AwaitingDecision);
        }
        var local = hearing.Fork();
        Check(local.RegisterShares([a, b with { Paid = 9 }, c]) && local.Authorize(true));
        local.AdvanceTo(local.DueAt!.Value);
        Check(local.Transfer(60) && !local.ReadyForWorks);
        Check(hearing.RegisterShares([a,b,c]) && !hearing.Authorize(false) && hearing.Authorize(true));
        Check(!hearing.Authorize(true) && !hearing.Transfer(60) && !hearing.ReadyForWorks);
        hearing.AdvanceTo(hearing.DueAt!.Value - 1);
        Check(!hearing.Transfer(59) && hearing.CentralPaid == 0);
        hearing.AdvanceTo(hearing.Minute + 1);
        Check(hearing.Transfer(59) && !hearing.ReadyForWorks && hearing.Transfer(60));
        Check(hearing.CentralPaid == 60 && hearing.ReadyForWorks && !hearing.Transfer(1));
    }

    private static void RailPlay()
    {
        string[] root = ["rail", "start"];
        var pending = WinterOffice.Reform(root);
        Check(pending.Title == "谷桥算在哪一份预算里？" && pending.Choices.Select(c => c.Id).SequenceEqual(["finance", "cities"]));
        Check(Traverse(WinterOffice.Reform, "rail") == 8);
        Check(WinterOffice.Reform("rail", "start", "finance", "resume", "present").Detail.Contains("财政部三城预算并列表"));
        Check(WinterOffice.Reform("rail", "start", "cities", "resume", "present").Detail.Contains("三城自报出资意向书"));
        Check(WinterOffice.Reform("speaker", "prepare", "handover").Choices.Length <= 4);
        Throws<ArgumentException>(() => WinterOffice.Reform("rail", "start", "resume"));
        Throws<ArgumentException>(() => WinterOffice.Reform("rail", "start", "finance", "cities"));
        Throws<ArgumentException>(() => WinterOffice.Reform("rail", "start", "finance", "present"));
        Throws<ArgumentException>(() => WinterOffice.Reform("rail", "start", "finance", "resume", "agree"));
    }
}
