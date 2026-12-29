using static Nolan.Core.Winter.Economy.Settlement;

namespace Elm;

public record Family(string Name,string Members,string Work,string Goal,decimal Savings,decimal[] Basket,
    decimal DayRate,decimal Fixed,decimal Wish);
public record Choice(int Shift=0,int Market=0,int Aid=0,bool Credit=false,bool Draw=true,
    bool Repay=true,int Priority=0,bool Wish=false,int Future=0,int Rail=0,bool OddJob=false);
public record Month(int Number,Choice Choice,int Days,string Employment,decimal Earned,decimal Due,
    decimal BackPay,decimal Other,decimal LateGrant,decimal Pending,decimal SelfFood,decimal Kit,
    string Path, Bill Bill,decimal FoodDays,decimal PerCoin, decimal DailyFood,
    decimal[] Prices,decimal[] Stock,string Result,int WishMonth);
public record History(Family Family,List<Month> Months);

public static class Year
{
    // Illustrative households, not a weighting of the population.
    public static readonly Family[] Homes = [
        new("仓场临工","夫妻和一个孩子","靠一人按天领工钱","带孩子听一场午后音乐会",0,[9,7,5,2,1],1,0,1),
        new("装订工一家","姐弟和母亲","姐姐按天计酬，母亲做针线","给家里添一张唱片",5,[9,7,5,2,1],1,5,3),
        new("城郊菜农","夫妻和两个孩子","短工、卖菜和自用菜蔬","为春日出游买四张车票",3,[12,5,6,2,2],.7m,7,2),
        new("旧站旅店","经营旅店的两人","一人跑腿，另一人照应旅店，按净所得入账","为客厅添一只挂钟",8,[7,6,4,2,2],.6m,9,4)
    ];
    public static readonly int[] Seasons = [100,100,80,60,40,30,30,30,50,70,90,100];
    public static readonly int[] Shifts = [24,20,26,27,24,24,20,0,24,20,24,26];
    public static readonly int[] Markets = [0,0,0,0,0,0,1,0,0,2,3,0];
    public static Choice[] Preset(int id) => Enumerable.Range(0,12).Select(i => id switch
    {
        0 => new Choice(Market:Markets[i]),
        1 => new Choice(1),
        2 => new Choice(3,Wish:true),
        3 => new Choice(i is 1 or 2 ? 5 : i==3 ? 6 : 1, i==1 ? 2 : i==4 ? 1 : 0),
        _ => throw new ArgumentException()
    }).ToArray();

    public static History Run(int home,Choice[] plan)
    {
        if ((uint)home>=Homes.Length || plan.Length>12) throw new ArgumentException();
        var h = Homes[home];
        Book book = Book.Open(h.Savings);
        var result = new List<Month>();
        decimal due = 0, pending = 0;
        int path = 0, previous = 24, wishMonth = 0;
        for (int i=0;i<plan.Length;i++)
        {
            var c = plan[i] ?? throw new ArgumentException();
            if ((uint)c.Shift>7 || (uint)c.Market>5 || (uint)c.Aid>6 || (uint)c.Future>2 ||
                (uint)c.Rail>2 || (home<2 && c.Rail!=0) || ((home!=1 || i!=8) && c.Future!=0)) throw new ArgumentException();
            int days = c.Shift switch { 0 => Shifts[i], 1 or 6 => 24, 2 => 20, 3 => 27, 4 => 0, 5=>10, _=>25 };
            bool delay = c.Shift==6 || c.Shift==0 && i==5;
            string status = days<12 && previous<12 ? "连续缺工" : days<22 ? "工作不足" :
                days>26 ? "过劳" : "正常";
            decimal earned = days*h.DayRate, back = due;
            due = delay ? earned : 0;
            var other = h.Fixed + (home==2 && c.Rail>0 ? 3 : home==3 && c.Rail==2 ? -4 : 0)
                + (c.OddJob ? 1 : 0);
            var prices = Ledger.Par;
            if (c.Market is 1 or 4) prices[0]=120;
            if (c.Market==5) prices[1]=110;
            if (c.Market==4) prices[2]=125;
            // September is the only intake. A place and consent are assumed for either route.
            if (i==8 && home==1) path=c.Future;
            if (path==2) other += 3;
            decimal[] need = h.Basket.Select((v,k)=>Post(v*prices[k]/100*(k==2 ? Seasons[i]/100m : 1))).ToArray();
            if (path==1) need[4]+=2;
            var stock = need.ToArray();
            if (c.Market==2) stock[2]=Post(need[2]*.4m);

            decimal self=home==2 ? Post((i is >=4 and <=9 ? 4 : 2)*prices[0]/100) : 0;
            // Stock loss applies only to the food sought on the market.
            stock[0] = Post((need[0]-self)*(c.Market==3 ? .7m : 1));
            decimal kit = c.Aid==4 ? Math.Min(need[2],4) : 0;
            decimal late=pending;
            pending = c.Aid==2 ? 4 : 0;
            decimal grant=late+(c.Aid==1 ? 4 : c.Aid==6 ? 2 : 0);
            var bill = Ledger.Close(book,earned-due+back+other,grant,need,prices,stock,
                [self,0,kit,0,0],c.Credit ? 4 : 0,c.Draw,c.Repay,c.Priority,c.Wish && wishMonth==0 ? h.Wish : 0);
            if (bill.Extra>0) wishMonth=i+1;
            string outcome = bill.Extra>0 ? h.Goal+"，这月办到了。" :
                bill.Short>0 ? (bill.Missing>0 ? "柜台缺货，手里有钱也未必买齐。" : "现钱不够，有些需要只能搁下。") :
                bill.Credit>0 ? "东西买齐了，赊账要留到下个月还。" :
                bill.Returned>0 ? "还了一笔旧账。那笔钱不算本月新买的东西。" :
                c.Wish && wishMonth==0 ? "等还清欠款、留够一个月生活费，再实现心愿。" : "日用已备齐，余钱留下。";
            var food = bill.Lines[0];
            result.Add(new(i+1,c,days,status,earned,due,back,other,late,pending,self,kit,
                path switch { 1=>"继续求学，每月需 2", 2=>"入行学徒，每月带回 3", _=>"维持原状" },
                bill,30*(food.Sales+food.Kind)/food.Need,30/food.Need,food.Need/30,prices,stock,outcome,wishMonth));
            previous=days;
            book=bill.End;
        }
        return new(h,result);
    }
}
