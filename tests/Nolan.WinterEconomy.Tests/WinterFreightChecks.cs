using Nolan.Content.Winter;
using Nolan.Core.Winter;
using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.WinterCalibration;

internal static partial class Program
{
    private static void WinterDispatchChecks()
    {
        var ordinary = Example with { Route = "" };
        foreach (var route in new[] { "", "stagger", "reroute" })
        {
            var order = ordinary with { Route = route };
            var before = WinterMarket.Evaluate(order with { Day = Day(10, 15), DayMinute = 1439 });
            var closed = WinterMarket.Evaluate(order with { Day = Day(10, 15), DayMinute = 1440 });
            var skipped = WinterMarket.Evaluate(order with { Built = false });
            var accepted = WinterMarket.Evaluate(order with { Day = Day(10, 16) });
            Check(skipped.ArrivalDay == Day(12, 21) && skipped.Food == 9.15m);
            Check(before.ArrivalDay == skipped.ArrivalDay && before.Food == skipped.Food);
            Check(closed.ArrivalDay == skipped.ArrivalDay && closed.Food == skipped.Food);
            Check(accepted.ArrivalDay == Day(12, route == "stagger" ? 19 : 18));
            Check(accepted.Food == (route == "reroute" ? 9.10m : 9m));
        }

        // 同一份仓场申请，分别保留无事故和必须答复两种实际判定。全程在内存中走完两篇。
        var pack = WinterLibrary.Load();
        var game = WinterSession.Create(pack, "freight");
        Check(game.Start(Role.Oswin).Accepted);
        while (game.Active!.Orders.All(o => o.Scene != "yard")) Answer(game, "");
        var pending = game.Capture();
        var seen = new HashSet<string>();
        for (ulong seed = 1; seed <= 24 && seen.Count < 2; seed++)
        {
            var branch = WinterSession.Restore(pack, pending, seed);
            Check(branch.Next().Accepted);
            var scene = branch.Active!.Pending!;
            if (!seen.Add(scene)) continue;
            Check(scene is "route" or "coal");
            if (scene == "coal") Finish(branch, "", 27, 980);
            else
            {
                var detour = WinterSession.Restore(pack, branch.Capture());
                Finish(branch, "stagger", 28, 944);
                Finish(detour, "reroute", 27, 980);
            }
        }
        Check(seen.SetEquals(["route", "coal"]));

        static void Answer(WinterSession current, string route)
        {
            if (current.Active!.Pending == null) Check(current.Next().Accepted);
            var scene = current.View().Scene!;
            string pick = scene.Id switch
            {
                "yard" => "deputy", "coal" => "wait", "route" => route,
                _ => scene.Choices.First(c => c.Allowed).Id
            };
            Check(current.Answer(scene.Id, pick).Accepted);
        }

        static void Finish(WinterSession branch, string route, int arrival, int received)
        {
            while (branch.Active != null) Answer(branch, route);
            Check(branch.Start(Role.Ilena).Accepted);
            while (branch.Active != null) Answer(branch, route);
            var days = branch.ReviewAid()!.Days;
            Check(days.First(d => d.Cargo).Minute == Day(12, arrival) * Academy.DayMinutes);
            Check(days[^1].Delivered == received && days[^1].Distributed == (received - 800) * 10);
        }
    }
}
