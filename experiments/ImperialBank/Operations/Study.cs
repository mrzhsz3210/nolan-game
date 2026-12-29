using Nolan.Core.Finance;
using static Nolan.Core.Finance.FinanceMode;
using static BankOperations.Instrument;
using System.Globalization;

namespace BankOperations;
internal static class Study
{
    internal static readonly Change[] Support = [new(Rate,200),new(Budget,4,2),new(Reserve,15),new(Notes,2),new(Term,60)];
    internal static readonly Change[] Tight = [new(Rate,800),new(Budget,0,0),new(Reserve,27),new(Notes,0),new(Term,6)];
    public static Run Begin(FinanceMode mode=Manual)=>new Run().Do(new("open",(int)mode));
    public static Run Issue(this Run game,params Change[] batch)=>game.Do(new("draft",Changes:batch)).Do(new("issue"));
    public static Run Traverse(Run game,int until=60)
    {
        while(game.Month<until)
        {
            if(game.Finished)game=game.Do(new("extend"));
            if(game.Pending!=Petition.None)game=game.Do(new("answer",0));
            else game=game.Do(new("tick",until-game.Month));
        }
        return game;
    }
    internal static Run Correct(Run g)
    {
        var approved=g.Orders.ActiveAt(g.Month+1).Year;
        var aid=Math.Min(2,approved/3);
        return g.Issue([..Support.Select(x=>x.Tool==Budget ?
            new Change(Budget,Math.Min(4,approved-aid),aid) : x)]);
    }
    public static Run Path(string name) => name switch
    {
        "neutral" => Traverse(Begin()),
        "active" => Traverse(Begin().Issue(Support)),
        "tight" => Traverse(Begin().Issue(Tight)),
        "repair" => Traverse(Correct(Traverse(Begin().Issue(Tight),15))),
        "late" => Traverse(Correct(Traverse(Begin().Issue(Tight),24))),
        "managed" => Traverse(Begin(Managed)),
        "guided" => Traverse(Begin(Guided)),
        _ => throw new ArgumentException("Unknown study.")
    };
    public static void Compare()
    {
        Console.WriteLine("plan,period,real_work,days_lost,fill,real_gdp,cost,need_gap,job_pay,liquid,debt,interest,arrears,shock,harvest,notes,bank_cash");
        foreach(string name in new[]{"neutral","active","tight","repair","late","managed","guided"})
        {
            var game=Path(name);
            foreach(var m in game.Months.Skip(1))
            {
                var x=m.World;
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"{name},{x.Month},{x.Work:F2},{m.LostDays:F5},{m.Credit!.Fill:F5},{x.Real:F2},{x.Cost:F4},{x.Gap:F2},{x.At("白榆").SectorPay:F2},{x.FreeCash:F2},{x.Treasury.Principal:F2},{x.Interest:F2},{x.Treasury.Payable:F2},{x.WorkRisk.Phase},{x.UnservedTons:F2},{m.Banks.Office.Outstanding:F2},{m.Banks.Bank.Cash:F2}"));
            }
        }
    }
}
