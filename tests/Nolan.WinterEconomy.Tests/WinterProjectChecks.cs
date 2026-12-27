using System.Runtime.CompilerServices;
using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.Academy;
using static Nolan.Core.Winter.Economy.WinterCalibration;
using static Nolan.Core.Winter.Economy.WinterMarket;

public static class WinterProjectChecks
{
    private static readonly string[] First = ["rail", "private", "share", "start"];
    private static readonly string[] AtHalf = [.. First, "both", "next", "deliver", "next", "spur", "next"];

    public static void Run()
    {
        var begin = At();
        Check(begin.Choices.Select(x => x.Id).SequenceEqual(["rail", "housing", "water"]));
        Check(At("water", "map").Title == begin.Title);
        Check(At("rail", "private").Data.Office.Sections.Count == 0);
        Reject("rail", "private", "start");
        Reject("rail", "army", "start");
        Reject("rail", "army", "order", "union");
        Reject("housing", "army");
        Reject("water", "local", "start", "inspect");
        Reject("water", "local", "start", "lab", "social", "ledger");
        Reject("rail", "private", "share", "start", "lab", "social", "bridge");

        var issued = At(First).Data;
        var oneDay = At([.. First, "both", "day"]).Data;
        Check(oneDay.Elapsed == 1 && oneDay.Academy.Worked["bridge"] == DayMinutes);
        Check(At([.. First, "both", "day", "day", "next"]).Data.Elapsed == 20);
        Check(issued.Office.Funding.Central.Cash == 8500 - 3000 - 800);
        Check(issued.Office.Funding.Local.Cash == 1800 - 1000);
        Check(issued.Office.Sections["main"].Terms.Delivery.Local == 300);
        Check(issued.Office.Free(BridgeCrew.Id) == 0 && issued.Office.Units[BridgeCrew.Id].PrivateUse == 1);
        var stopped = At([.. First, "both", "next", "hold"]).Data;
        Check(stopped.Office.Sections["main"] is { Completed: 20, Holding: 100 });
        Check(stopped.Office.Sections["spur"].Completed == 30 && stopped.Academy.Completed.ContainsKey("forms"));
        Check(stopped.Freight == 0 && stopped.Elapsed == 30);
        var partial = At([.. First, "both", "next", "limited"]).Data;
        Check(partial.Office.Sections["main"] is { Completed: 25, Holding: 0 });
        var fourth = At([.. First, "both", "next", "deliver", "next"]).Data;
        Check(fourth.Office.Sections["spur"].Phase == SitePhase.AwaitingInspection && fourth.RailVolume == 0);
        Check(At([.. First, "both", "next", "deliver", "next", "spur"]).Data.RailVolume == 0);
        var half = At(AtHalf).Data;
        Check(half.Elapsed == 50 && half.Office.Sections["main"].Completed == 50);
        Check(half.Office.Sections["spur"].Phase == SitePhase.Accepted && half.Office.Free("spur") == 1);
        Check(half.Academy.Benefits is { Construction: .25m, Verification: .05m });
        Check(half.Academy.Ledger is { Paid: 300, Payable: 100, Unapproved: > 0 });
        Check(half.RailVolume == 0 && half.Freight == 240);
        var almost = At([.. AtHalf, "next", "next"]).Data;
        Check(almost.Completed == 90 && almost.Accepted == null && almost.RailVolume == 0);
        var filed = At([.. AtHalf, "next", "next", "inspect"]).Data;
        Check(filed.Accepted == 111 && filed.RailVolume == 90 && filed.Office.Free(BridgeCrew.Id) == 1);
        Check(filed.Office.Units[BridgeCrew.Id].DailyCapacity == 2 && filed.Office.Funding.Central.Principal == 2700);
        Check(filed.Office.Sections["main"].Paid == 11000 && filed.Office.Sections["spur"].Paid == 2000);
        Check(filed.OrderCity == "铎林" && filed.Wages == 300 && filed.LaborDays == 300);
        string[] shop = [.. AtHalf, "next", "next", "inspect", "account", "shop"];
        Check(At(shop).Detail.Contains("合计卖出60，未满足20"));
        var credit = At([.. shop, "credit"]);
        Check(credit.Detail.Contains("赊出20，合计卖出80") && credit.Detail.Contains("可进60洛朗"));
        var paid = At([.. shop, "credit", "repay"]);
        Check(paid.Detail.Contains("收回20") && paid.Detail.Contains("合计卖出80") && paid.Detail.Contains("可进80洛朗"));
        Check(paid.Data.Office.Funding == filed.Office.Funding);
        Check(At([.. shop, "credit", "repay", "coins"]).Detail == At(shop).Detail);
        Reject([.. shop, "credit", "repay", "repay"]);
        Reject([.. AtHalf, "account", "shop"]);
        Reject([.. AtHalf, "next", "next", "inspect", "inspect"]);
        Reject([.. AtHalf, "next", "next", "inspect", "finish", "lab"]);

        // 日20停研，日30换人续研。初代核验署名不动，二代取代旧加成，未研究的十日不收费。
        string[] pause = [.. First, "both", "next", "lab", "natural", "pause", "site", "deliver"];
        var paused = At(pause).Data;
        Check(paused.Academy.Worked["bridge"] == 20 * DayMinutes && paused.Academy.Slots[0] == null);
        Check(paused.Academy.Ledger.Expense == Settlement.Post((20m * 300 + 25m * 100) / 31));
        Check(paused.Academy.Completed["forms"] == Patron.Princess);
        string[] resume = [.. pause, "lab", "funds", "handover", "lab", "natural", "bridge", "lab",
            "social", "ledger", "site", "next", "spur", "next", "next", "next", "next"];
        var late = At(resume).Data;
        Check(late.Completed == 92 && late.Academy.Completed["bridge"] == Patron.Princess);
        Check(late.Academy.Completed["forms"] == Patron.Princess && late.Academy.Completed["ledger"] == Patron.Emperor);
        Check(late.Academy.Benefits is { Verification: .10m, Accuracy: .10m, Construction: .25m });
        Check(At([.. resume, "inspect"]).Data.Accepted == 112);
        var swapped = At([.. First, "both", "next", "lab", "natural", "pause", "cloth", "site",
            "deliver", "next", "spur", "next", "next"]).Data;
        Check(swapped.Academy.Benefits is { Stability: 1, Construction: 0 });
        Check(swapped.Academy.Worked["bridge"] == 20 * DayMinutes);
        var fundsFirst = At([.. AtHalf, "lab", "funds", "cash"]).Data.Academy.Ledger;
        Check(fundsFirst is { Paid: 400, Payable: 0, Unapproved: > 0 });
        var grantFirst = At([.. AtHalf, "lab", "funds", "grant"]).Data.Academy.Ledger;
        Check(grantFirst is { Paid: 300, Payable: > 100, Unapproved: 0 });
        var settled = At([.. AtHalf, "lab", "funds", "grant", "cash"]).Data;
        Check(settled.Academy.Ledger == new StudyLedger(half.Academy.Ledger.Expense));
        Check(settled.Office.Funding == half.Office.Funding);
        Reject([.. AtHalf, "lab", "funds", "grant", "grant"]);

        var water = At("water", "local", "start", "both", "next").Data;
        Check(water.Office.Sections["main"] is { Completed: 20, Repair: 4, Repaired: 0 } && water.LaborDays == 60);
        var repair = At("water", "local", "start", "both", "next", "limited").Data;
        Check(repair.Office.Sections["main"] is { Completed: 21, Repair: 0, Repaired: 4 });
        Check(repair is { LaborDays: 75, Wages: 75 } && repair.Office.Funding == water.Office.Funding);
        Check(At("water", "local", "start", "both", "next", "limited", "account").Detail.Contains("主段工日75，工钱75"));
        Check(At("water", "local", "start", "both", "next", "hold").Data.LaborDays == 60);
        var first = RunToEnd(["water", "local", "start"], "deliver", true);
        var last = RunToEnd(["water", "local", "start"], "hold", true);
        Check(first is { Completed: 94, Accepted: 115, Grain: 980, LaborDays: 312, Wages: 312 });
        Check(first.Office.Sections["main"] is { Completed: 100, Repaired: 4, Paid: 5000 });
        var negotiated = RunToEnd(["water", "local", "union"], "deliver", true);
        Check(negotiated.Wages == 343.2m && negotiated.Office.Funding == first.Office.Funding);
        Check(last.Grain == 900 && last.Accepted > first.Accepted);
        Check(RunToEnd(["water", "local", "start"], "deliver", false).Grain == 900);
        var regular = RunToEnd(["housing", "local", "start"], "deliver", false);
        var deal = RunToEnd(["housing", "local", "union"], "deliver", false);
        Check(regular is { NewHomes: 50, OrderCity: "白榆", Wages: 360 } && deal.Wages == 396);
        Check(regular.Office.Funding == deal.Office.Funding && regular.Completed == deal.Completed);

        // 7份投标逐份核准，交叉运输、双席和要求退件条件。任何显示阶段都可原样重放。
        foreach (string[] contract in new string[][] {
                     First, ["rail", "local", "union"], ["rail", "army", "order", "start"],
                     ["housing", "private", "start"], ["housing", "local", "union"],
                     ["water", "local", "start"], ["water", "imperial", "union"] })
        foreach (string eventId in new[] { "deliver", "limited", "hold" })
        foreach (bool labs in new[] { false, true })
        {
            var accepted = RunToEnd(contract, eventId, labs);
            var resent = RunToEnd(contract, eventId, labs, true);
            Check(resent.Accepted == accepted.Accepted + 3 && resent.Office.Funding == accepted.Office.Funding);
            Check(accepted.LaborDays == (accepted.Kind switch { WorksKind.Irrigation => 312, WorksKind.Rail => 300, _ => 360 }));
            Check(resent.LaborDays == accepted.LaborDays && resent.Wages == accepted.Wages);
            Check(accepted.Office.Sections.Values.All(x => x.Reserved == 0 && x.Phase == SitePhase.Accepted));
        }

        var saved = At(AtHalf);
        string original = saved.History[0];
        saved.History[0] = "篡改";
        saved.Choices[0] = new("invalid", "");
        var repeated = At(AtHalf);
        Check(repeated.History[0] == original && repeated.Choices[0].Id == "next");
        Check(repeated.Detail == saved.Detail && repeated.History.Length == AtHalf.Length);
    }

    private static ProjectState RunToEnd(string[] contract, string disruption, bool study, bool recheck = false)
    {
        var path = new List<string>(contract);
        if (study) path.Add("both");
        for (int n = 0; n < 25; n++)
        {
            var state = At([.. path]);
            var keys = state.Choices.Select(x => x.Id).ToArray();
            if (keys.Length == 0) return state.Data;
            if (keys.Contains("account")) At([.. path, "account", "back"]);
            if (state.Data.Accepted.HasValue) At([.. path, "account", "shop", "credit", "repay"]);
            if (keys.Contains("lab")) At([.. path, "lab", "back"]);
            path.Add(keys.Contains(disruption) ? disruption : keys.Contains("spur") ? "spur" :
                recheck && keys.Contains("return") ? "return" : keys.Contains("inspect") ? "inspect" :
                keys.Contains("finish") ? "finish" : "next");
        }
        throw new InvalidOperationException("工程未能结束。");
    }

    private static ProjectView At(params string[] path)
    {
        var view = Projects(path);
        Check(view.Title.Length is > 0 and <= 20 && view.Detail.Length is > 0 and <= 160);
        Check(view.Choices.Length <= 4 && view.Choices.All(c => c.Label.Length is > 0 and <= 30));
        Check(view.History.Length == path.Length && view.History.All(s => s.Length is > 0 and <= 30));
        var data = view.Data;
        var funds = data.Office.Funding;
        Check(funds.Local.Cash + funds.Central.Cash + data.Office.Sections.Values.Sum(s => s.Paid)
            == 8500 + 1800 + funds.Central.Principal);
        Check(data.Office.Units.Keys.All(id => data.Office.Free(id) >= 0));
        Check(data.Academy.Minute == (Day(5) + data.Elapsed) * DayMinutes);
        Check(data.Academy.Ledger.Paid <= data.StudyFunds && data.Academy.Ledger.Paid +
            data.Academy.Ledger.Payable <= data.StudyLimit);
        if (data.Accepted == null) Check(data.Grain == 0 && data.RailVolume == 0 && data.NewHomes == 0);
        return view;
    }

    private static void Reject(params string[] path)
    {
        try { Projects(path); }
        catch (ArgumentException) { return; }
        throw new InvalidOperationException("错误执行操作 " + string.Join("/", path));
    }

    private static void Check(bool pass, [CallerArgumentExpression(nameof(pass))] string? expression = null)
    {
        if (!pass) throw new InvalidOperationException($"工程与研究院核验失败 {expression}");
    }
}
