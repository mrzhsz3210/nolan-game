using Nolan.Core.Winter.Politics;
using static Nolan.Core.Winter.Politics.WinterCabinet;
using static Nolan.Core.Winter.Politics.WinterPoliticsData;
using static Nolan.Core.Winter.Politics.PolicyProgram;

internal static partial class Program
{
    private static EndingWorkshop Play(params string[] actions)
    {
        var labels = new List<string>();
        var page = Endings();
        for (int step = 0; step <= actions.Length; step++)
        {
            Check(page.Route is "open" or "ban" or "one");
            Check(page.Title.Length is > 0 and <= 28 && page.Detail.Length is > 0 and <= 150);
            Check(page.History.SequenceEqual(labels));
            Check(page.Choices.Length <= 4 && page.Choices.Select(c => c.Id).Distinct().Count() == page.Choices.Length);
            Check(page.Choices.All(c => c.Label.Length is > 0 and <= 22 && !string.IsNullOrWhiteSpace(c.Id)));
            Check(page.Closed == (page.Choices.Length == 0));
            var content = page.Title + page.Detail + string.Join("", page.Choices.Select(c => c.Label));
            Check(!new[] { "退位", "主线", "隐藏", "通关", "成就" }.Any(content.Contains));
            if (step < actions.Length)
            {
                labels.Add(page.Choices.Single(m => m.Id == actions[step]).Label);
                page = Endings(actions[..(step + 1)]);
            }
        }
        return page;
    }

    private static void WorkshopNormal()
    {
        var before = At(11, 10);
        var initial = Play();
        Check(initial is { Route: "open", Closed: false } && !initial.Choices.Any(m => m.Id == "one"));
        var preview = Play("ban");
        Check(preview is { Route: "open", Closed: false } && preview.Detail.Contains("39 威望"));
        Check(preview.Detail.Contains("不能回到常规施政") && preview.Choices.Length == 2);
        var back = Play("ban", "cancel");
        Check(back.Title == initial.Title && back.Detail == initial.Detail && back.Choices.SequenceEqual(initial.Choices));
        var founded = Play("found");
        Check(founded.Title.Contains("议会照常") && founded.Detail.Contains("27 票赞成，19 票反对"));
        Check(founded.Detail.Contains("9 人留任") && founded.Detail.Contains("现需 108"));
        var session = Play("found", "debate");
        Check(session.Detail.Contains("冬赈案") && session.Choices.Any(c => c.Id == "sign"));
        var signed = Play("found", "debate", "sign");
        Check(signed is { Route: "open", Closed: false } && signed.Detail.Contains("已经签署"));
        Check(!signed.Choices.Any(c => c.Id is "sign" or "debate" or "found"));
        Check(At(11, 10) == before && Opening.Roster.IncumbentCount == 46);
    }

    private static void WorkshopVotes()
    {
        var lost = Play("other", "loss");
        Check(lost.Detail.Contains("22 票赞成，24 票反对"));
        var forced = Play("other", "loss", "force");
        Check(forced.Detail.Contains("9 人留任") && forced.Detail.Contains("现需 116"));
        var kept = Play("other", "loss", "accept", "wait");
        Check(kept.Detail.Contains("现需 104") && kept.Choices.Any(c => c.Id == "one"));
        var expired = Play("other", "loss", "accept", "wait", "wait");
        Check(expired.Detail.Contains("现需 100") && !expired.Choices.Any(c => c.Id == "one"));
        var fadingParty = Play("found", "wait", "wait", "debate", "sign");
        Check(fadingParty.Detail.Contains("现需 100") && fadingParty.Choices.Any(c => c.Id == "one"));
        var tie = Play("other", "tie");
        Check(tie.Detail.Contains("23 票赞成，23 票反对"));
        Check(tie.Choices.Select(c => c.Id).SequenceEqual(["recuse", "insist", "advice"]));
        Check(Play("other", "tie", "insist").Title.Contains("新党成立"));
        Check(!Play("other", "tie", "recuse").Title.Contains("新党成立"));
        Check(!Play("other", "tie", "insist").Detail.Contains("兄妹信任"));
        var counsel = Play("other", "tie", "advice");
        Check(counsel.Detail.Contains("不能代投") && counsel.Choices.Select(c => c.Id).SequenceEqual(["recuse", "insist"]));
        var heard = Play("other", "tie", "advice", "recuse", "debate", "sign");
        Check(heard.Detail.Contains("兄妹信任 +2") && heard.Detail.Contains("已经签署") && !heard.Title.Contains("新党成立"));
        var against = Play("other", "tie", "advice", "insist", "debate", "sign");
        Check(against.Detail.Contains("兄妹信任 −2") && against.Detail.Contains("已经签署"));
        Check(against.Detail.Contains("9 人留任") && against.Detail.Contains("23 票赞成，23 票反对"));
        Throws<ArgumentException>(() => Endings("advice"));
        Throws<ArgumentException>(() => Endings("other", "tie", "advice", "advice"));
        Throws<ArgumentException>(() => Endings("other", "tie", "insist", "advice"));
        var decline = Play("other", "decline", "debate", "sign");
        Check(decline.Detail.Contains("已经签署") && !decline.Choices.Any(c => c.Id == "one"));
    }

    private static void WorkshopMonopoly()
    {
        var normal = Play("found");
        var warning = Play("found", "one");
        Check(warning is { Closed: false, Route: "open" } && warning.Detail.Contains("不可撤回"));
        var back = Play("found", "one", "cancel");
        Check(back.Title == normal.Title && back.Detail == normal.Detail);
        foreach (var route in new string[][] { ["found"], ["plan"], ["other", "loss", "force"], ["other", "tie", "insist"] })
        {
            var ending = Play([.. route, "one", "confirm"]);
            Check(ending is { Closed: true, Route: "one", Choices.Length: 0 });
            Check(ending.Title.Contains("议会解散") && ending.Title.Contains("只读"));
            Check(ending.Detail.Contains("唯一合法政党") && ending.Detail.Contains("没有签署"));
        }
        var firstSigned = Play("found", "debate", "sign", "one", "confirm");
        Check(firstSigned.Detail.Contains("已经签署") && firstSigned.Detail.Contains("尚无到户回报"));
        Throws<ArgumentException>(() => Endings("one"));
        Throws<ArgumentException>(() => Endings("found", "confirm"));
        Throws<ArgumentException>(() => Endings("found", "one", "confirm", "cancel"));
    }

    private static void WorkshopProhibition()
    {
        var ban = Play("ban", "confirm");
        Check(ban is { Route: "ban", Closed: false, Choices.Length: 3 });
        Check(ban.Detail.Contains("14 日") && ban.Detail.Contains("法定 45 席") && ban.Detail.Contains("在任 29 人"));
        Check(ban.Detail.Contains("16 席暂缺") && ban.Detail.Contains("威望余 61"));
        var details = new HashSet<string>();
        foreach (string leader in new[] { "free", "retire", "arrest" })
        foreach (var route in BanRoutes)
        {
            string[] path = ["ban", "confirm", leader, route.Id];
            var locked = Play(path);
            Check(locked.Title.Contains(route.Sequence[0].Name) && locked.Choices.All(c => c.Id is "next" or "finish"));
            var ending = Play([.. path, "finish"]);
            Check(ending is { Closed: true, Route: "ban", Choices.Length: 0 });
            Check(ending.Title.Contains("只读") && ending.Detail.Contains("175 日"));
            Check(details.Add(ending.Detail));
            var near = Play([.. path, "next", "next", "next", "next"]);
            Check(near.Title.Contains("154 日") && near.Choices.Single().Id == "finish");
            var full = Play([.. path, "next", "next", "next", "next", "finish"]);
            Check(full.Title == ending.Title && full.Detail == ending.Detail);
            Throws<ArgumentException>(() => Endings([.. path, "local"]));
            Throws<ArgumentException>(() => Endings([.. path, "finish", "debate"]));
        }
        Check(Play("found", "ban", "confirm", "free", "local", "finish").Closed);
        var choice = Court().Ban(Reform, true).AdvanceTo(32 * Day).DecideLeader(LeaderDisposition.Arrest);
        Throws<InvalidOperationException>(() => choice.DecideLeader(LeaderDisposition.Free));
        Throws<InvalidOperationException>(() => choice.ChooseDirection("return", LeaderDisposition.Free));
        Check(choice.ChooseDirection("return", LeaderDisposition.Arrest).Disposition == LeaderDisposition.Arrest);
    }

    private static void WorkshopTree()
    {
        Check(Endings().CrisisTree.Length == 0 && Endings("ban").CrisisTree.Length == 0);
        Check(Endings("ban", "cancel").CrisisTree.Length == 0);
        Check(Endings("plan", "one", "confirm").CrisisTree.Length == 0);
        var first = Endings("ban", "confirm").CrisisTree;
        Check(first.Length == 14 && first.DistinctBy(x => x.Id).Count() == 14);
        Check(first.All(n => n.Description.Length is > 0 and <= 36 && n.Effect.Length is > 0 and <= 32));
        Check(first[0] is { Step: 0, Route: "", State: "done", Days: 14 });
        Check(first[^1] is { Step: 5, Route: "", State: "future", Days: 21 });
        Check(first.Skip(1).All(t => t.State == "future"));
        var screen = Endings("ban", "confirm", "free");
        var preview = screen.CrisisTree;
        Check(preview.Where(n => n.State == "ready").Select(n => n.Route).SequenceEqual(screen.Choices.Select(c => c.Id)));
        Check(preview.Count(n => n.State == "future") == 10);
        Check(Endings("ban", "confirm", "arrest").CrisisTree.SequenceEqual(preview));
        foreach (var route in BanRoutes)
        {
            var branch = preview.Where(n => n.Route == route.Id || n.Route.Length == 0).ToArray();
            Check(branch.Length == 6 && branch.Sum(n => n.Days) == 175);
            Check(branch.Select(n => n.Step).SequenceEqual(Enumerable.Range(0, 6)));
            Check(branch.Skip(1).Select(n => n.Name).SequenceEqual(route.Sequence.Select(f => f.Name)));
            string[] path = ["ban", "confirm", "free", route.Id];
            for (int step = 1; step <= 5; step++)
            {
                var current = Endings(path);
                var tree = current.CrisisTree;
                Check(tree.Single(n => n.State == "running").Id == branch[step].Id);
                Check(current.Title.Contains(branch[step].Name));
                Check(tree.Count(n => n.State == "done") == step);
                Check(tree.Count(n => n.State == "locked") == 8);
                Check(tree.All(n => n.State != "ready"));
                Check(tree.Where(n => n.State == "locked").All(n => n.Route != route.Id && n.Route != ""));
                path = [.. path, step == 5 ? "finish" : "next"];
            }
            var final = Endings(path);
            Check(final.Closed && final.CrisisTree.Count(n => n.State == "locked") == 8);
            Check(final.CrisisTree.Where(n => n.State == "done").Select(n => n.Id).SequenceEqual(branch.Select(n => n.Id)));
            Check(Endings("ban", "confirm", "free", route.Id, "finish").CrisisTree.SequenceEqual(final.CrisisTree));
        }
        preview[0] = preview[^1];
        Check(Endings("ban", "confirm", "free").CrisisTree[0] == first[0]);
    }

    private static void WorkshopIsolation()
    {
        var initial = Endings();
        initial.Choices[0] = new("hacked", "改动");
        var state = Endings("found");
        state.History[0] = "改动";
        Check(Endings().Choices[0].Id == "found" && Endings("found").History[0] != "改动");
        Throws<ArgumentException>(() => Endings("hacked"));
        Throws<ArgumentException>(() => Endings("found", "found"));
        Throws<ArgumentException>(() => Endings("ban", "confirm", "cancel"));
        Throws<ArgumentException>(() => Endings("ban", "confirm", "finish"));
        Throws<ArgumentException>(() => Endings("ban", "confirm", "free", "arrest"));
        Throws<ArgumentException>(() => Endings("ban", "confirm", "free", "chair", "sign"));
        Throws<ArgumentException>(() => Endings("other", "loss", "accept", "force"));
        Throws<ArgumentException>(() => Endings("other", "decline", "one"));
        Throws<ArgumentException>(() => Endings("plan", "one", "confirm", "debate"));
        Check(Endings().History.Length == 0);
    }
}
