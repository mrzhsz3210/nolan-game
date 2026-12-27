using Nolan.Core.Winter;
using Nolan.Core.Winter.Office;
using Nolan.Core.Winter.Politics;
using static Nolan.Core.Winter.Office.WinterOffice;

internal static partial class Program
{
    private static void RivalCouriers()
    {
        var sign = new RivalStep(0, "白榆:pledge");
        var deliver = new RivalStep(2, "白榆:keep");
        var waiting = Rival(Dispute(), sign);
        Check(waiting is { Stage: "terms", Closed: false, OswinSpent: 5 });
        Check(waiting.Board.Pledges.Single() is { Status: "pending", Due: 7, Completed: null });
        Check(!waiting.Board.Active && waiting.Board.Spirit == "" && waiting.Choices.Any(x => x.Id == deliver.Id));
        Check(waiting.Choices.All(x => x.Id is "terms" or "ask" or "白榆:keep"));
        var byHand = Rival(Dispute(), sign, deliver);
        Check(byHand.Board.Pledges.Single() is { Status: "kept", Completed: 2 });
        Check(!byHand.Choices.Any(x => x.Id == deliver.Id) && byHand.OswinSpent == 5);
        var signed = Rival(Dispute(), sign, deliver, SignedTerms);
        var courier = Rival(Dispute(), sign, SignedTerms);
        foreach (var finished in new[] { signed, courier, Rival(Dispute(), sign, new(2, "ask")) })
        {
            Check(finished.Board.Pledges.Single() is { Completed: 2, Status: "kept" });
            Check(finished.Board.Receipts.Where(r => r.Id == "keep").Single() is { Agreed: true, Cost: 0 });
            Check(finished.Papers.Count(x => x.Contains("复核函")) == 1);
            Check(ElmTownOf(finished).Pie == ElmTownOf(waiting).Pie && finished.OswinSpent == 5 + finished.Paid);
        }
        var late = Rival(Dispute(8), sign, new(8, "terms"));
        Check(late.Board.Pledges.Single().Status == "broken" && late.Board.Receipts.All(r => r.Id != "keep"));
        Check(late.Board.Receipts.Single(x => x.Id == "broken").Cost == 0);
        var replay = Dispute(original: [sign, deliver, SignedTerms]);
        var own = Rival(replay, sign);
        Check(own.Board.Pledges.Single() is { Role: "Ilena", Status: "pending" });
        Check(own.Choices.Any(c => c.Id == "白榆:keep") && own.OswinSpent == 5 && own.IlenaSpent == 5);
        var second = Rival(replay, sign, Reject, Split);
        Check(second is { Paid: 0, Forked: true, OswinSpent: 5, IlenaSpent: 5 });
        Check(second.Board.Pledges.Single().Status == "kept" && second.Board.Receipts.Count(x => x.Id == "keep") == 1);
        var stopped = replay with { Events = [new(1, "System", "洛维恩", "stripped")] };
        Check(Rival(stopped, sign, deliver, Assent).Board.Pledges.Single() is { Status: "kept", Completed: 2 });
        var letter = new RivalStep(0, "洛维恩:pledge");
        var receipt = new RivalStep(2, "洛维恩:keep");
        var talks = Dispute(original: [Envoy, new(2, "ask")]);
        var denied = Rival(talks, letter, Counter);
        Check(denied.Stage == "reply" && denied.Choices.Any(x => x.Id == receipt.Id));
        var sent = Rival(talks, letter, Counter, receipt, Assent);
        Check(sent.Board.Pledges.Single() is { Status: "kept", Completed: 2 });
        Check(sent.Papers.Count(x => x.Contains("复核函")) == 1);
        Throws<ArgumentException>(() => Rival(talks, letter, Counter, receipt, receipt));
        Throws<ArgumentException>(() => Rival(Dispute(), sign, deliver, deliver));
        Throws<ArgumentException>(() => Rival(Dispute(), sign, SignedTerms, deliver));
    }

    private static void RivalEvents()
    {
        ElmOrder[] events = [new(1, "System", "洛维恩", "cabinet"), new(14, "System", "铎林", "court"),
            new(21, "System", "铎林", "ilena"), new(35, "System", "白榆", "kept")];
        foreach (int day in new[] { 0, 1, 2, 14, 21, 28, 35, 41, 56, 57, 60 })
        {
            var condition = Dispute(day, false) with { Events = events.Where(x => x.Day <= day).ToArray() };
            var active = Rival(condition, Envoy);
            var terms = Rival(condition with { Closing = true }, Envoy);
            Check(active.Board.Active && !terms.Board.Active);
            Check(active.Board.Cities.Select(x => x.Pie).SequenceEqual(terms.Board.Cities.Select(x => x.Pie)));
            Check(terms.Board.Oswin + terms.Board.Ilena + terms.Board.Neutral == 20);
            Check(active.IlenaSpent == terms.IlenaSpent && active.Board.Points == terms.Board.Points);
            Check(ElmTownOf(terms).Description.Contains("核对表") == (day >= 35));
            Check(RivalBytes(terms) == RivalBytes(Rival(condition with { Closing = true }, Envoy)));
        }
        var simultaneous = Rival(Dispute(1, false), Envoy, new(0, "洛维恩:envoy"), new(0, "铎林:envoy"));
        Check(simultaneous.Board.Receipts.Length == 3 && simultaneous.OswinSpent == 12);
        var publicOrder = Dispute(1, false, [Envoy, new(7, "白榆:local"), new(14, "terms")]);
        Check(RivalBytes(Rival(publicOrder)) == RivalBytes(Rival(publicOrder with
            { Original = [Envoy, new(7, "铎林:envoy"), new(14, "ask")] })));
        var archived = publicOrder with { OriginalEvents = [events[1]] };
        Check(RivalBytes(Rival(publicOrder)) == RivalBytes(Rival(archived)));
        Throws<ArgumentException>(() => Rival(archived with { Events = [events[0]] }));
        Throws<ArgumentException>(() => Rival(archived with { Original = null }));
    }

    private static void RivalInputChecks()
    {
        var sample = Dispute();
        var invalid = sample with { Original = [Envoy, Envoy, SignedTerms] };
        Throws<ArgumentException>(() => Rival(invalid));
        Throws<ArgumentException>(() => Rival(sample with { Original = [] }));
        Throws<ArgumentException>(() => Rival(sample with { Original = [Envoy] }));
        Throws<ArgumentException>(() => Rival(sample with { Original = [Envoy, new(4, "terms")] }));
        Throws<ArgumentException>(() => Rival(sample with { OriginalStyle = 3 }));
        Throws<ArgumentException>(() => Rival(sample with { Style = -1 }));
        Throws<ArgumentException>(() => Rival(sample with { Events = [new(1, "Ilena", "白榆", "envoy")] }));
        Throws<ArgumentException>(() => Rival(sample with { Events = [new(3, "System", "铎林", "court")] }));
        Throws<ArgumentException>(() => Rival(sample with { Events = [new(0, "System", "洛维恩", "close")] }));
        Throws<ArgumentException>(() => Rival(sample, new RivalStep(1, "白榆:envoy"), Envoy));
        Throws<ArgumentException>(() => Rival(sample, new RivalStep(3, "白榆:envoy")));
        Throws<ArgumentException>(() => Rival(sample, new RivalStep(2, "白榆:kept")));
        Throws<ArgumentException>(() => Rival(sample, new RivalStep(2, "白榆:envoy:Ilena")));
        Throws<ArgumentException>(() => Rival(sample, Assent));
        Throws<ArgumentException>(() => Rival(sample with { Closing = false }, SignedTerms));
        Throws<ArgumentException>(() => Rival(sample with { Original = [Envoy, SignedTerms] }, SignedTerms));
    }

    private static void RivalLocalAnswers()
    {
        // 找一对相同种子下，仅受地方倾向影响、重新判定会改变答复的条件。
        static ulong FindSample(Func<ulong, bool> passes) =>
            Enumerable.Range(0, 256).Select(i => (ulong)i).First(passes);
        static bool Answer(params ElmOrder[] orders) =>
            ElmContest.Read(orders[^1].Day, "Oswin", orders).Receipts.Last().Agreed == true;
        ElmOrder Ask(ulong seed) => new(1, "Oswin", "白榆", "ask", seed);
        ulong selected = FindSample(seed => Answer(Ask(seed)) &&
            !Answer(new(0, "Ilena", "白榆", "local"), Ask(seed)));
        var old = new RivalStep(1, "白榆:ask", selected);
        var response = Rival(Dispute(original: [old, SignedTerms]), new(0, "白榆:local"), Assent);
        Check(ElmTownOf(response).Pie == new ElmPie(36, 47, 17));
        Check(ElmTownOf(response).Reply == "" && response.Board.Receipts.Single().Role == "Ilena");
        Check(response.OswinSpent == 2 + response.Paid);
        // 改变重要条件后，原篇在受理消息送达当天又问了一次。重演沿用当天的第二份回函。
        var court = new ElmOrder(14, "System", "白榆", "court");
        ulong failed = FindSample(seed => !Answer(Ask(seed)));
        ulong yes = FindSample(seed => Answer(Ask(failed), court, new(14, "Oswin", "白榆", "ask", seed)));
        RivalStep[] steps = [new(1, "白榆:ask", failed), new(14, "白榆:ask", yes), new(14, "terms")];
        var changed = Dispute(14) with { Events = [court] };
        var filed = Rival(changed, steps);
        Check(filed.Board.Receipts.Select(r => r.Agreed).SequenceEqual([false, true]));
        var again = Rival(changed with { Original = steps }, new(0, "白榆:local"), new(14, "accept"));
        Check(ElmTownOf(again).Pie == new ElmPie(33.5m, 44.5m, 22m));
        Check(again.OswinSpent == 4 + again.Paid && again.Substitutions.Length == 0);
    }

    private static void RivalPrice()
    {
        RivalStep[] visits = [new(0, "弗罗斯特托尔:local"), new(0, "施瓦茨坦:local"), new(0, "魏桑德:local")];
        RivalStep[] reply = [Deferral, new(1, "洛维恩:local"), new(1, "施泰因布吕克:local")];
        var thin = Dispute() with { Start = new(OswinPoints: 19) };
        var prior = Rival(thin, [.. visits, SignedTerms]);
        Check(prior.OswinSpent == 19 && prior.Paid == 1 && prior.Board.Points == 0);
        var same = Rival(thin with { Original = [.. visits, SignedTerms] }, [.. reply, Assent]);
        Check(same.Board.Ilena > same.Board.Oswin && same.Paid == 1 && same.OswinSpent == 19);
        Check(same.Papers[^1] == prior.Papers[^1]);
        var open = thin with { Original = [.. visits, new(2, "ask")] };
        var unmet = Rival(open, reply);
        Check(!unmet.Choices.Any(x => x.Id == "accept"));
        var revision = Rival(open, [.. reply, Counter]);
        Check(revision.Agreement == "counter" && !revision.Forked && revision.Paid == 1);
        var funded = open with { Start = new(OswinPoints: 21) };
        var negotiated = Rival(funded, [.. reply, Assent]);
        Check(negotiated.OswinSpent == 21 && negotiated.Paid == 3);
    }

    private static void RivalSameDay()
    {
        var today = Dispute(1, false) with { Style = 2 };
        var before = Rival(today);
        var visit = new RivalStep(1, "白榆:envoy");
        var after = Rival(today, visit);
        var another = Rival(today, visit, new(1, "铎林:envoy"));
        Check(before is { Round: 1, IlenaSpent: 6 } && !before.History[0].Contains("白榆"));
        Check(after is { Round: 1, IlenaSpent: 6 } && before.History.SequenceEqual(after.History.Take(1)));
        Check(another is { Round: 1, IlenaSpent: 6 } && after.History.SequenceEqual(another.History.Take(2)));
        Check(ElmTownOf(after).Lead == "Oswin");
        var later = Rival(today with { Day = 4 }, visit);
        Check(later is { Round: 2, IlenaSpent: 12 } && ElmTownOf(later).Lead == "Ilena");
        Check(later.History.Take(2).SequenceEqual(after.History));
        Check(ElmTownOf(Rival(today, Envoy)).Lead == "Ilena");
        var undisclosed = Rival(today with { Start = new(CityPromise: true) });
        Check(undisclosed.History.SequenceEqual(before.History) && undisclosed.IlenaSpent == before.IlenaSpent);
    }

    private static void RivalResponseStyles()
    {
        var neutral = Dispute(original: [new(0, "白榆:local"), new(1, "白榆:envoy"), SignedTerms]) with
            { Events = [new(1, "System", "白榆", "oswin")], OriginalStyle = 1 };
        var gentle = Rival(neutral with { Style = 0 }, new(0, "白榆:local"), Envoy, Counter);
        var standard = Rival(neutral, new(0, "白榆:local"), Envoy, Counter);
        Check(gentle.NeedsReview && standard.Stage == "reply" && ElmTownOf(standard).Lead == "Neutral");
        Check(standard.OswinSpent == gentle.OswinSpent && ElmTownOf(standard).Pie == ElmTownOf(gentle).Pie);
        var even = Dispute(original: [Envoy, new(2, "ask")]) with { OriginalStyle = 1 };
        RivalStep[] reply = [new(1, "洛维恩:local"), new(1, "施泰因布吕克:local"), new(1, "基弗瑙:envoy"), Counter];
        var firm = Rival(even with { Style = 2 }, reply);
        Check(firm.Board.Ilena == firm.Board.Oswin && firm.Stage == "reply" && firm.OswinSpent == 4);
        Check(Rival(even, reply) is { Agreement: "counter", Paid: 1 });
        Check(Rival(even with { Style = 2 }, [.. reply, Assent]) is { Agreement: "terms", Paid: 2 });
    }

    private static void RivalEscalation()
    {
        var start = Dispute(11) with { Start = new(OswinPoints: 15) };
        RivalStep[] prior = [new(0, "洛维恩:local"), new(10, "洛维恩:local"), new(11, "terms")];
        var crown = Rival(start, prior);
        Check(crown is { OswinSpent: 15, Paid: 1 } && crown.Board.Points == 0);
        Check(crown.Board.Receipts.Select(r => r.Cost).SequenceEqual([6, 8]));
        var reply = Rival(start with { Original = prior }, new(1, "洛维恩:local"), new(11, "洛维恩:local"), new(11, "accept"));
        Check(reply is { OswinSpent: 15, Paid: 1, IlenaSpent: 14 } && reply.Board.Points == 6);
        Check(reply.Board.Receipts.Select(r => r.Cost).SequenceEqual([6, 8]));
        Check(reply.Papers[^1] == crown.Papers[^1] && reply.Substitutions.Length == 0);
        Throws<ArgumentException>(() => Rival(start with { Start = new(OswinPoints: 14) }, prior));
    }

    private static void RivalDrawShortage()
    {
        RivalStep[] old = [new(0, "基弗瑙:draw"), new(0, "弗罗斯特托尔:local"),
            new(0, "施瓦茨坦:local"), new(0, "魏桑德:local"), Envoy,
            new(21, "基弗瑙:draw"), new(21, "terms")];
        RivalStep[] reply = [new(0, "基弗瑙:local"), new(10, "基弗瑙:local"), new(20, "基弗瑙:local")];
        var crown = Rival(Dispute(21), old);
        Check(crown.Signed);
        var source = Dispute(21, original: old) with { OriginalEvents = [] };
        var early = Rival(source with { Closing = false }, reply);
        var replay = Rival(source, reply);
        Check(replay.Choices.Any(c => c.Id == "accept") && !replay.NeedsReview);
        Check(replay.Substitutions.Single().Contains("改从洛维恩") && replay.OswinSpent == 18);
        Check(early.Substitutions.SequenceEqual(replay.Substitutions) && early.OswinSpent == 18);
        var agreement = Rival(source, [.. reply, new(21, "accept")]);
        Check(agreement.OswinSpent == crown.OswinSpent && agreement.Paid == 1 && !agreement.Forked);
        var loose = Rival(source with { Start = new(OswinPoints: 21) }, [.. reply, new(21, "accept")]);
        Check(loose.Substitutions.Single().Contains("未擅改") && loose.OswinSpent == 21);
        var palace = agreement.Board.Cities[0];
        var alternative = loose.Board.Cities[0];
        Check(palace.Name == "洛维恩" && alternative.Pie.Oswin - palace.Pie.Oswin == 12);
        Check(OriginalSupport(agreement) == OriginalSupport(loose));
        static decimal OriginalSupport(ElmRivalView view) => view.Board.Cities.Single(c => c.Name == "基弗瑙").Pie.Oswin;
    }

    private static void RivalRecallImpossible()
    {
        var cities = ElmContest.Read(0, "Oswin", []).Cities;
        RivalStep[] old = [.. cities.Select(city => new RivalStep(0, city.Name + ":draw")),
            .. cities.Where(c => c.Name is not ("白榆" or "洛维恩" or "希尔施富特" or "叙德代希" or "基弗瑙"))
                .Select(c => new RivalStep(0, c.Name + ":envoy")), new(21, "基弗瑙:draw"), new(21, "terms")];
        var preview = Rival(Dispute(21), old[..^1]);
        Check(preview.Choices.Any(x => x.Id == "terms"), $"上篇不足 {preview.Board.Points} {preview.Detail}");
        var first = Rival(Dispute(21), old);
        RivalStep[] defection = [new(0, "基弗瑙:local"), new(10, "基弗瑙:local"), new(20, "基弗瑙:local")];
        var replay = Dispute(21, original: old) with { OriginalEvents = [], Personal = true };
        var blocked = Rival(replay, defection);
        Check(blocked.MustRestoreOriginal && blocked.NeedsReview && !blocked.Forked);
        Check(blocked.Choices.Select(x => x.Id).SequenceEqual(["restore", "branch"]));
        Check(first.Paid == 2 && blocked.Review[0].Contains("第 10 日") && blocked.Review[1].Contains("第 21 日"));
        var original = Rival(replay, [.. defection, new(21, "restore")]);
        Check(RivalBytes(original) == RivalBytes(first));
        var revised = Rival(replay, [.. defection, new(21, "branch")]);
        Check(revised is { Closed: true, MustReplay: true, ForkDay: 10, Paid: 0, OswinSpent: 20 });
        Throws<ArgumentException>(() => Rival(replay, [.. defection, new(21, "accept")]));
        Throws<ArgumentException>(() => Rival(replay, [.. defection, new(21, "restore"), new(21, "branch")]));
    }
}
