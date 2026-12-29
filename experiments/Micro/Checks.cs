using System.Text.Json;
using Nolan.Macro;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Elm;

public static class Checks
{
    static int count;
    static void Assert(bool value,string name)
    {
        if (!value) throw new InvalidOperationException($"FAIL {name}");
        count++;
    }
    static void Reject(Action action,string name)
    {
        try { action(); }
        catch (ArgumentException) { count++; return; }
        throw new InvalidOperationException("Accepted "+name);
    }
    static string Json(object value)=>JsonSerializer.Serialize(value);
    public static void Run()
    {
        count=0;
        Assert(Post(1.005m)==1 && Post(1.015m)==1.02m && Split(1,1,1,1).Sum()==1,"posting");
        Families();
        Batches();
        Home();
        Cross();
        Console.WriteLine($"PASS {count} assertions incl. 640 complete hundred-household pairs and 480 simulated family years");
    }

    static void Families()
    {
        Month One(Choice c)=>Year.Run(0,[c]).Months[0];
        var normal=One(new(1));
        Assert(normal.Bill.Need==24 && normal.Earned==24 && normal.DailyFood==.30m &&
            normal.Bill.Lines.Select(l=>l.Need).SequenceEqual(Ledger.Winter),"winter");
        Assert(One(new(2)).Bill.Short==4 && One(new(1,1)).Bill.Short==1.8m &&
            One(new(2,1)).Bill.Short==5.8m && One(new(1,1)).DailyFood==.36m,"prices");
        Assert(One(new(2,OddJob:true)).Bill.Short==3,"one more");
        Assert(One(new(1,2)).Bill.Missing==3 && One(new(1,3)).FoodDays==21,"physical stock");
        Assert(One(new(1,2,4)).Bill is { Kind:4,Grant:0,Missing:0,Saved:4 },"delivered fuel");
        Assert(One(new(4,2,1)).Bill is { Gap:17,Missing:3 },"cash plus stock");
        Assert(One(new(2,0,3)).Bill.Short==4 && One(new(2,0,5)).Bill.Short==4,"unclaimed");
        var mutual=Year.Run(0,[new(2,Aid:6,Credit:true),new(1),new(3)]).Months;
        Assert(mutual[0].Bill.Credit==2 && mutual[1].Bill.End.Owed==2 && mutual[2].Bill.Returned==2,"mutual aid");
        var late=Year.Run(0,[new(2,Aid:2,Credit:true),new(1),new(1)]).Months;
        Assert(late[0].Bill is { Grant:0,Credit:4 } && late[1].Bill is { Grant:4,Returned:4,Sales:24,Collected:28 }
            && late[2].Bill is { Grant:0,Returned:0 },"cash once");
        var earn=Year.Run(0,[new(6),new(1),new(1)]).Months;
        Assert(earn[0].Due==24 && earn[0].Bill.Income==0 && earn[1].Bill.Income==48 &&
            earn[2].BackPay==0,"pay once");
        Assert(Year.Run(0,[new(5),new(4)]).Months.Last().Employment=="连续缺工","short work");
        Assert(One(new(3)).Employment=="过劳" && One(new(2)).Employment=="工作不足","days");
        var rented=One(new(5,Priority:1));
        Assert(rented.Bill.Lines[0].Short==0 && rented.Bill.Lines[1].Gap==7,"priority");
        var held=Year.Run(0,[new(3),new(2,Draw:false)]).Months.Last();
        Assert(held.Bill.Start.Savings==3 && held.Bill.Short==4 && held.Bill.End.Savings==3,"keep savings");
        Assert(Year.Run(0,[new(3),new(2)]).Months.Last().Bill.Short==1,"use savings");
        var school=Year.Preset(1); school[8]=new(1,Future:1);
        var study=Year.Run(1,school).Months;
        school[8]=new(1,Future:2);
        var learn=Year.Run(1,school).Months;
        Assert(study[7].Bill.End.Savings==learn[7].Bill.End.Savings &&
            learn[11].Bill.End.Savings-study[11].Bill.End.Savings==20,"September paths");
        decimal Other(int h,int rail)=>Year.Run(h,[new(1,Rail:rail)]).Months[0].Other;
        Assert(Other(2,1)==Other(2,2) && Other(2,1)==Other(2,0)+3 &&
            Other(3,1)==Other(3,0) && Other(3,2)==Other(3,0)-4,"passengers");
        foreach (int h in Enumerable.Range(0,4))
        {
            var happy=Year.Run(h,Year.Preset(2));
            decimal x=happy.Months.Sum(m=>m.Bill.Extra);
            int first=happy.Months.Single(m=>m.Bill.Extra>0).Number;
            Assert(x==happy.Family.Wish && happy.Months.Skip(first-1).All(m=>m.WishMonth==first)
                && happy.Months.Take(first-1).All(m=>m.WishMonth==0),"one wish");
            if (h==3) Assert(first==4 && x==4,"one clock");
            Console.WriteLine($"{happy.Family.Name} · first and only wish {first}, cost {x}");
            foreach (int preset in Enumerable.Range(0,4))
                Assert(Json(Year.Run(h,Year.Preset(preset)))==Json(Year.Run(h,Year.Preset(preset))),"replay");
        }
        var rng=new Random(129);
        for (int n=0;n<480;n++)
        {
            int h=n%4;
            bool Flag()=>rng.Next(2)==1;
            var plan=Enumerable.Range(0,12).Select(i=>new Choice(rng.Next(8),rng.Next(6),rng.Next(7),
                Flag(),Flag(),Flag(),rng.Next(3),Flag(),h==1&&i==8?rng.Next(3):0,h>=2?rng.Next(3):0,Flag())).ToArray();
            var a=Year.Run(h,plan).Months;
            Assert(a.Sum(m=>m.Earned+m.Other)==a.Sum(m=>m.Bill.Income)+a.Last().Due &&
                a.Sum(m=>m.Bill.Saved)+a.First().Bill.Start.Savings==a.Last().Bill.End.Savings &&
                a.Sum(m=>m.Bill.Credit-m.Bill.Returned)==a.Last().Bill.End.Owed &&
                a.All(m=>m.Bill.End.Owed<=4 && m.FoodDays is >=0 and <=30) &&
                a.Count(m=>m.Bill.Extra>0)<=1,"random year "+n);
            plan[10]=new(4);
            Assert(Json(a.Take(10))==Json(Year.Run(h,plan).Months.Take(10)),"sealed months");
        }
        Reject(()=>Year.Run(0,new Choice[13]),"13 months");
        Reject(()=>Year.Run(0,[new(1,Future:1)]),"invalid school");
        Reject(()=>Year.Run(2,[new(9)]),"bad shift");
        Reject(()=>Ledger.Close(Book.Open(),.001m,0,Ledger.Winter,Ledger.Par,Ledger.Winter,new decimal[5]),"sub-heller");
        Console.WriteLine("PASS family / prices / employment / aid / routes / replay");
    }

    static void Batches()
    {
        Hundred.Roll Roll(int aid=0,bool tab=false,bool scarcity=false,bool even=false,int tech=0,bool collect=true)
            =>Hundred.Run(even,aid,tab,scarcity,tech,collect);
        Assert(Roll(even:true).First is { Pay:2400,Cash:2400,Short:0,Saved:0 },"甲");
        Assert(Roll().First is { Pay:2400,Cash:2320,Sales:2320,Short:80,Saved:80,ShortHomes:20 },"乙");
        var credit=Roll(tab:true);
        Assert(credit.First is { Pay:2400,Cash:2320,Sales:2400,Credit:80,Funded:2320,Short:0 } &&
            credit.Groups.Single(x=>x.Count==80).First is { Saved:1,Credit:0 } &&
            credit.Groups.Single(x=>x.Count==20).First is { Saved:0,Credit:4 } &&
            credit.Second is { Repaid:0,Owed:80 },"credit ownership");
        Assert(Roll(1).First is { Grant:80,Cash:2336,Saved:144,Gap:64,ShortHomes:20 } &&
            Roll(2).First is { Grant:80,Cash:2400,Saved:80,Gap:0,ShortHomes:0 },"distribution");
        foreach (int stage in new[]{3,4,5,8,9}) Assert(Roll(stage).First is { Grant:0,Short:80 },"not claimed");
        Assert(Roll(6).First is { Grant:40,Short:40,ShortHomes:10 },"partial");
        Assert(Roll(4,true).Second is { Grant:80,Cash:2400,Sales:2400,Collected:2480,Owed:0,Repaid:80 }
            && Roll(4,true,collect:false).Second.Owed==80,"repay");
        Assert(Roll(2,scarcity:true).First is { Grant:80,Missing:400,Gap:0 } &&
            Roll(7,scarcity:true).First is { Grant:0,Kind:80,Missing:320,Gap:0 },"physical shortage");
        Assert(Enumerable.Range(0,4).Select(k=>Roll(tech:k).Days).SequenceEqual([400,320,400,480]),"productivity");
        foreach (int i in Enumerable.Range(0,640))
        {
            var x=Roll(i%10,i/10%2!=0,i/20%2!=0,i/40%2!=0,i/80%4,i/320!=0);
            Assert(x.Groups.Sum(g=>g.Count)==100 && x.First.Pay==2000+x.Days &&
                x.First.Sales+x.First.Short+x.First.Kind==2400 && x.Second.Sales==2400 &&
                x.First.Credit-x.Second.Repaid==x.Second.Owed && x.Second.Collected==2400+x.Second.Repaid &&
                x.First.Pay+x.Second.Pay+x.First.Grant+x.Second.Grant==
                    x.First.Collected+x.Second.Collected+x.Second.Savings,"paired months");
        }
        Reject(()=>new ReliefBatch(4,4,4,4,4,4).Deliver(0,1),"second disbursement");
        Console.WriteLine("PASS 2400 / 2320 / 2336 / 2480 / technology / shortage");
    }

    static void Home()
    {
        string[] steps=["note","hear","allow","salary","tell","buy","leave","give","close","next"];
        Winter At(int i)=>Winter.Replay(steps[..i]);
        Assert(At(1).View() is { Actor:"温特",Household:null,Wish:null } && At(1).Stock==1,"private wish");
        Assert(At(2) is { Public:120,Celestine:3,Myrrh:7 } && At(2).View().Case==null,"fee");
        Assert(At(3) is { Public:116,Celestine:7,Myrrh:7 } &&
            At(4) is { Public:110,Celestine:7,Myrrh:13 },"transfer");
        Assert(At(5).View() is { Household:null,Professional:20,Message:not null,Case:not null,Wish:null },"knowledge");
        Assert(At(6) is { Public:110,Celestine:2,Myrrh:13,Paid:5,Stock:0 } &&
            At(6).View() is { Item:null,Case:null,Stock:"已售罄",Professional:null } &&
            !Json(At(6).View()).Contains("温特"),"sold privately");
        Assert(At(8) is { Owner:"M",Paid:5,Stock:0 } && At(8).View().Item=="温特送的缎带","gift");
        Assert(At(10) is { Public:100,Celestine:6,Myrrh:19,Paid:5 } &&
            Json(At(10).View())==Json(At(10).View()),"calendar");
        var own=Winter.Replay(["walk","busy","allow","salary","quiet","skip","own","rest"]);
        Assert(own is { Owner:"M",Myrrh:8,Celestine:7,Stock:0 },"own purchase");
        Assert(Winter.Replay(["walk","busy","allow","salary","quiet"]).View() is
            { Message:null,Case:null,Household:null },"not informed");
        Reject(()=>Winter.Replay(["note","hear","allow","allow"]),"second allowance");
        Reject(()=>Winter.Replay([..steps[..6],"own"]),"sold out");
        Reject(()=>Winter.Replay([..steps[..8],"give"]),"gift twice");
        Console.WriteLine("PASS Winter transfers, knowledge, stock and gift");
    }

    static void Cross()
    {
        var a=Bridge.Read(0); var b=Bridge.Read(1); var c=Bridge.Read(2); var d=Bridge.Read(3);
        Assert(a.Rows.All(x=>x.Old==x.New && x.City==x.Combined) && a.NewOrder==a.OldOrder,"identity");
        Assert(b.OriginalCity==731789.83m && b.CombinedCity==731179.88m &&
            b.Segments.Sum(x=>x.Bill.Gap)==609.95m && b.NewOrder<b.OldOrder,"cash");
        Assert(c.CombinedCity==a.OriginalCity && c.Rows.Sum(x=>x.New.Next.Owed)==609.95m &&
            c.NewOrder==b.NewOrder && c.NewOrder==d.NewOrder && c.NewOrder==c.NewFactor,"credit");
        Assert(c.LightOrder>d.LightOrder && c.ServiceOrder<d.ServiceOrder &&
            c.LightPay==18271.86m && d.LightPay==18257.02m &&
            c.ServicePay==22220.23m && d.ServicePay==22244.62m,"industry feedback");
        Assert(c.Rows[3].Added.Cash==1971.33m && d.Rows[3].Added.Cash==1689.31m &&
            c.Rows[4].Added.Cash==1126.21m && d.Rows[4].Added.Cash==1408.23m,"category");
        foreach (var r in new[]{a,b,c,d})
        {
            Assert(r.Prices[0]==102.0816m && r.Workers==818 && r.Pay==18537.46m && r.Days==19632 &&
                r.Rows.Sum(x=>x.Added.MissingGoods)==689.34m && r.NewFood==r.OldFood,"actual");
            foreach(var row in r.Rows)
            {
                var x=row.Added;
                Assert(row.Combined.Sales==row.City.Sales-row.Removed.Sales+x.Sales &&
                    row.Combined.Cash==row.City.Cash-row.Removed.Cash+x.Cash &&
                    x.Sales==x.Cash+x.CreditSales && row.New.Collected==row.Combined.Cash &&
                    row.New.Next.Owed==x.CreditSales && x.MissingGoods==row.Removed.MissingGoods,"rejoin");
                Reject(()=>row.New.Next.Close(row.Combined,1),"duplicate month");
            }
            Console.WriteLine($"PASS 34→35 city {r.CombinedCity}, cash {r.Rows.Sum(x=>x.New.Collected)}, order {r.NewOrder:F8}");
        }
    }
}
