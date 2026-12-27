using Godot;
using Nolan.Core.Winter;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;
using Align = Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private readonly List<string> _quarters=new();
    private bool _badge;

    private void Seasons(Control host,float w,float h)
    {
        var nation=WinterProsperity.Observe(_quarters.ToArray());
        var previous=nation.Prior;
        float x=29,width=w-58;
        Txt(host,"冬赈以后的一年",25,Paper,x,14,width-209,46,_ui.Serif);
        Btn(host,"Badge",_badge?"收起国家概览":"查看国家概览",w-212,18,184,40,()=>{
            _badge=!_badge;Refresh();
        },_badge?Tone.Selected:Tone.Plain);
        Txt(host,$"1029 年   /   {nation.Cities} 城   ·   {nation.Population:#,##0} 人     上年收入差 {previous.Gap:0.##}，过劳占比 {previous.Overload*100:0.#}%",
            16,Soft,x,67,width-4,32);
        float[] cols=[0,.094f,.25f,.41f,.565f,.73f,.86f,1f];
        string[] heads=["季度","用工情景","产出同比","最低两成","最高两成","收入差","过劳占比"];
        float step=Math.Clamp((h-366)/5,40,53);
        for(int i=0;i<=4;i++)
        {
            float y=112+i*step;
            if(i%2==1)Mat(host,Dark).At(x-5,y,width+10,step);
            var row=i>0 && i<=_quarters.Count?nation.Data[i-1]:null;
            string[] data=i==0?heads:row==null?[$"第 {i} 季","待填","—","—","—","—","—"]:
                [$"第 {i} 季",row.Method,row.Growth is {} n?$"+{100*n:0.#}%":"缺同期",
                row.Income.Low.ToString("0.#"),row.Income.High.ToString("0.#"),
                row.Income.Gap.ToString("0.#"),$"{row.Income.Overload*100:0.#}%"];
            for(int j=0;j<7;j++)
                Txt(host,data[j],16,i==0?Gold:row==null?Dull:Paper,x+cols[j]*width,y,(cols[j+1]-cols[j])*width-7,step,
                    i==0?_ui.Bold:null,j>1?Align.Right:Align.Left);
        }
        float line=112+5*step;
        Line(host,x,line,width,Ochre);
        if(_badge)
        {
            host.Put(new CompassArt{MouseFilter=MouseFilterEnum.Ignore}).At(x,line+9,51,51);
            Txt(host,nation.Current,21,Gold,x+65,line+12,194,45,_ui.Serif);
            Para(host,nation.Current=="黄金年代"?"新订单正从二十城寄来。老车间的工时簿照常交到市府。":
                "订货簿越订越厚。临时工每天领两张工票，走廊里又摆上了过夜的长凳。",16,Soft,
                x+249,line+11,width-256,61);
        }
        else Para(host,"选择下一季二十城共同采用的用工情景。用 1028 年同期产出与合成收入指数比较，按各城居民和就业人数分别加权。",16,Soft,
            x,line+14,width,60);
        var methods=new[]{"集中赶工","增雇换班","订单收缩","缺同期数"};
        string[] keys=["rush","more","slow","gap"];
        for(int i=0;i<4;i++)
        {
            int k=i;
            Btn(host,"Quarter_"+keys[k],methods[k],x+width/4*i,h-169,width/4-6,42,()=>{
                _quarters.Add(keys[k]);_badge=false;Refresh();
            },Tone.Plain,16,"据此再试一季",_quarters.Count<4);
        }
        Btn(host,"PriorSeason","退回一季",x,h-68,135,40,()=>{
            _quarters.RemoveAt(_quarters.Count-1);_badge=false;Refresh();
        },Tone.Plain,16,"",_quarters.Count>0);
        Btn(host,"NewSeasons","重新试算",x+149,h-68,140,40,()=>{
            _quarters.Clear();_badge=false;Refresh();
        },Tone.Selected);
        Txt(host,"独立试算。上年各组收入按相同价格计算。",15,Lichen,x+306,h-68,width-310,40,null,Align.Right);
    }
}
