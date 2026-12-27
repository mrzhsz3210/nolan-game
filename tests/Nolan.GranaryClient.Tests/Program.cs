using System.Runtime.CompilerServices;
using Nolan.Game.Client;
using static Nolan.Content.Examples.GranaryExample;
using static Nolan.Core.Decisions.DecisionBlock;

static void Check(bool ok, [CallerArgumentExpression(nameof(ok))] string? what = null)
{
    if (!ok)
        throw new InvalidOperationException(what);
}

Check(GranaryCalendar.At(0) is { Month: "1028 年 1 月", MonthProgress: 0 });
Check(GranaryCalendar.At(31 * Day - 1).MonthProgress is > 0.999 and < 1);
Check(GranaryCalendar.At(31 * Day) is { Month: "1028 年 2 月", MonthProgress: 0 });
Check(GranaryCalendar.At(59 * Day).DocumentDate == "1028 年 2 月 29 日");
Check(GranaryCalendar.At(60 * Day) is { Month: "1028 年 3 月", MonthProgress: 0 });
Check(GranaryCalendar.At(366 * Day) is { Month: "1029 年 1 月", MonthProgress: 0 });
Check(GranaryCalendar.At((366 + 59) * Day).DocumentDate == "1029 年 3 月 1 日");
Console.WriteLine("PASS demo month boundaries / leap year");

foreach (var first in new[] { Entry.City, Entry.Overview })
{
    var game = new GranaryClient();
    Check(!game.Tick(1) && game.View.Minute == 0);
    Check(game.View.Transport?.Growth?.Value == 100 && game.View.Inspection is null);
    Check(game.Start(first) == None);
    Check(game.Start(first == Entry.City ? Entry.Overview : Entry.City) == InProgress);
    Check(game.View.Work?.Active?.InstanceId == FirstRequest);
    Check(game.View.Politics?.Balance == 35 && game.View.Allocation?.Balance == 30000);
    Check(game.View.Treasury?.Balance == 25000 && game.View.CityFunds?.Balance == 12000);
    Check(game.View.Has(Restricted) && game.View.Transport?.Growth?.Value == 80);
    game.Play();
    Check(game.Tick(1) && game.View.Minute == Day);
    game.Pause();
    Check(!game.Tick(10) && game.View.Minute == Day);
    game.SelectSpeed(4);
    game.Play();
    Check(game.Tick(1) && game.View.Minute == 5 * Day);
    game.FastForward();
    Check(!game.Running && game.View.Minute == ReviewAt && game.View.Transport?.Balance == 1600);
    var prompt = game.View.Question!;
    game.Play();
    Check(!game.Tick(1));
    game.FastForward();
    Check(game.Result == Waiting && game.View.Minute == ReviewAt);
    Check(game.Answer(prompt, "invalid") == Denied && game.View.Question != null);
    var choice = first == Entry.City ? Reroute : Stagger;
    Check(game.Answer(prompt, choice) == None && !game.Running && game.View.Question == null);
    Check(game.Answer(prompt, Reroute) == Stale && game.View.LastAnswer == choice);
    game.SelectSpeed(12);
    game.Play();
    Check(game.Tick(5) && !game.Running && game.View.Minute == FinishAt);
    Check(game.View.Transport is { Balance: 3600, Growth.Value: 110 });
    Check(game.View.Has(Expanded) && !game.View.Has(Restricted));
    Check(game.View.Inspection?.Block == None && game.Inspect() == None && game.Inspect() == AlreadyFinished);
    Check(game.Start(first) == CoolingDown);
    game.FastForward();
    Check(game.View.Work?.Block == None && game.Start(first) == None && game.View.LastAnswer is null);
    game.FastForward();
    if (game.View.Question is { } another)
    {
        Check(game.Answer(another, another.Options[0]) == None);
        game.FastForward();
    }
    Check(game.View.Work is { Block: Conditions, PublicReasonKey: Points });
    game = new GranaryClient();
    Check(game.View is { Minute: 0, Politics.Balance: 60, Inspection: null, LastAnswer: null });
    Console.WriteLine($"PASS {first} / {choice}");
}

// 晚开工，通过连续帧而非按钮快进，确认暂停、送达与完工均跟随核心时间。
var late = new GranaryClient();
late.Play();
Check(late.Tick(2.5) && late.View.Minute == 3600);
Check(late.Start(Entry.Overview) == None);
late.SelectSpeed(12);
for (int frame = 0; frame < 150; frame++)
    late.Tick(1d / 60);
Check(!late.Running && late.View.Minute == 3600 + ReviewAt);
Check(late.View.Work?.Active?.ElapsedMinutes == ReviewAt);
Check(late.Answer(late.View.Question!, Stagger) == None);
late.Play();
for (int frame = 0; frame < 180; frame++)
    late.Tick(1d / 60);
Check(!late.Running && late.View.Minute == 3600 + FinishAt && late.View.Inspection?.Block == None);
Console.WriteLine("PASS delayed start / frame playback");
