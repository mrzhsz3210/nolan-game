namespace Elm;

// A scene track. Each command is bound to one scene and cannot be accepted again.
public record Commons(decimal Opening,decimal Fees,decimal Allowance,decimal Salary,decimal Balance);
public record Perspective(int Scene,string Actor,string Text,decimal Wallet,decimal? Professional,
    Commons? Household,string? Message,string? Case,string? Stock,string? Wish,string? Item,
    Dictionary<string,string> Actions);
public sealed class Winter
{
    public decimal Public { get; private set; }=100;
    public decimal Celestine { get; private set; }=3;
    public decimal Myrrh { get; private set; }=7;
    public int Stock { get; private set; }=1;
    public int Paid { get; private set; }
    public int Scene { get; private set; }
    public string? Owner { get; private set; }
    bool told, wish, received, heard;
    public static Winter Replay(string[] actions)
    {
        if (actions.Length>10) throw new ArgumentException();
        var w=new Winter();
        foreach (var command in actions) w.Apply(command);
        return w;
    }
    public Perspective View()
    {
        bool m=Scene is 0 or 2 or 3 or 4 or 6 or 8 or 10;
        bool shop=Scene is 0 or 5 or 6;
        var actions=new Dictionary<string,string>();
        void Offer(string key,string label)=>actions.Add(key,label);
        string text;
        switch (Scene)
        {
            case 0:
                text="店里的蓝缎带只剩最后一卷，标价 5 洛朗。今天先记下，还是就此走过？";
                Offer("note","记下愿望，不预订"); Offer("walk","离开铺子"); break;
            case 1:
                text="事务所结清一笔 20 洛朗的委托费。另一户街坊愿意谈谈这月的房租，只同意私下核对租单。";
                Offer("hear","收款入公账，听她说说"); Offer("busy","只结清委托费"); break;
            case 2:
                text="家中收到委托费。先按原定安排交给温特一只纸封。";
                Offer("allow","发零用 4"); break;
            case 3:
                text="轮到自己的雇约了。照约领取薪俸，和公款分开保管。";
                Offer("salary","领薪俸 6"); break;
            case 4:
                text="温特问这个月家中周转如何。";
                Offer("tell","告知日用已留足"); Offer("quiet","稍后再谈"); break;
            case 5:
                text="路过那间铺子。今天可以拿自己的钱给没药挑一份礼物。";
                Offer("buy","用私款 5 买下缎带"); Offer("skip","留着零用"); break;
            case 6:
                text=Stock==0 ? "回来时货架已经空了。柜台没有留下买主姓名。" : "货架上还有一卷蓝缎带。";
                if (Stock>0) Offer("own","用自己的薪俸买下 · 5");
                Offer("leave","回家"); break;
            case 7:
                text=Owner=="C" ? "她回来了。要把包好的缎带递给她吗？" : "她回来了。晚饭前一起坐一会儿。";
                if (Owner=="C") Offer("give","把缎带送给她");
                Offer("rest","一起喝茶"); break;
            case 8:
                text=received ? "拆开纸包，里面是温特送的那卷缎带。" : "晚餐后，收好本月的账簿。";
                Offer("close","封存本月"); break;
            case 9:
                text="翻看上月的职业收入。新月到了，两只纸封照原约办理，今天不添别的开销。";
                Offer("next","转入下月 · 按约转付"); break;
            default:
                text="下月的零用与薪俸已转付。回看上个月，不会重发或重扣。"; break;
        }
        int fees=Scene>=2 ? 20 : 0;
        int allowance=Scene==10 ? 8 : Scene>=3 ? 4 : 0;
        int salary=Scene==10 ? 12 : Scene>=4 ? 6 : 0;
        return new(Scene,m?"没药":"温特",text,m?Myrrh:Celestine,m?null:fees,
            m ? new(100,fees,allowance,salary,Public) : null,
            !m && told ? "没药告诉我，发纸封那个月的日用已经留足。" : null,
            !m && heard ? "只获准私下核对租单，未授权公开或代理。" : null,
            shop ? Stock==0 ? "已售罄" : "蓝缎带 · 仅余一卷 · 5 洛朗" : null,
            m && wish ? Owner=="M" ? "已如愿" : "曾见蓝缎带 5 洛朗，未预订" : null,
            m && Owner=="M" ? received ? "温特送的缎带" : "自己买的缎带" :
            !m && Owner=="C" ? "包好的蓝缎带" : null,actions);
    }
    void Apply(string action)
    {
        if (!View().Actions.ContainsKey(action)) throw new ArgumentException("Out of sequence.");
        if (Scene==1) { Public+=20; heard=action=="hear"; }
        if (Scene is 2 or 9) { Public-=4; Celestine+=4; }
        if (Scene is 3 or 9) { Public-=6; Myrrh+=6; }
        switch(action)
        {
            case "note": wish=true; break;
            case "tell": told=true; break;
            case "buy": Celestine-=5; Owner="C"; Stock--; Paid+=5; break;
            case "own": Myrrh-=5; Owner="M"; Stock--; Paid+=5; break;
            case "give": Owner="M"; received=true; break;
        }
        Scene++;
        if (Stock<0 || Paid>5 || Math.Min(Celestine,Myrrh)<0 ||
            Public+Celestine+Myrrh+Paid!=(Scene>=2 ? 130 : 110)) throw new InvalidOperationException();
    }
}
