using Godot;
using Nolan.Core.Winter.Economy;
using static Nolan.Game.Interface.Ui;
using Nolan.Game.Interface;
using Align = Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private int _observed=-1;
    private bool _frozen;
    private void OpenSurvey()
    {
        _observed=-1;_frozen=false;
        OpenSheet("survey");
    }

    private void Survey(Control host,float h,bool review,Nolan.Core.Winter.PlayerView view)
    {
        var data=_play.Statistics(_observed,_frozen);
        if(data==null)
        {
            Txt(host,"等待当期报告送达。",21,Gold,39,17,480,48);
            Btn(host,"CloseSheet","收起    ×",W-157,20,111,41,Back);
            return;
        }
        static string Ten(decimal value)=>(value/10000m).ToString("#,##0.##");
        static string Rate(decimal? v)=>v?.ToString("+0.0;-0.0;0")+"%";
        int latest=data.Curve.Length;
        var selected=data.Month;
        string month=selected==0?"全年":$"{selected} 月";
        Txt(host,"帝国银行   /   二十城产出",25,Paper,39,15,403,48,_ui.Serif);
        Txt(host,"1028 年 "+month+"    ·    "+data.Reported+" 城齐报",17,Gold,435,17,346,45);
        if(_play.Statistics(11)?.Corrected==true)
        {
            Btn(host,"InitialSurvey",selected==11?"原报口径":"剔除补报试算",W-492,20,123,41,()=>{_frozen=true;Refresh();},_frozen?Tone.Selected:Tone.Plain);
            Btn(host,"LatestSurvey","含补报",W-360,20,112,41,()=>{_frozen=false;Refresh();},!_frozen?Tone.Selected:Tone.Plain);
        }
        Btn(host,"CloseSheet","收起    ×",W-157,20,111,41,()=>{if(review){_full="reports";_page=0;Refresh();}else Back();});
        Btn(host,"SurveyReport",selected==0?"查年报":"查原报",W-237,20,77,41,()=>OpenMonth(view,selected),Tone.Plain,15);
        Line(host,39,75,W-77,Ochre);
        float left=W*.54f,x=left+78,right=W-x-38;
        StatRow(host,39,94,left,("实际   /   万洛朗",Ten(data.Real)),("名义   /   万洛朗",Ten(data.Nominal)),
            ("人均实际   /   洛朗",data.PerCapita.ToString("N2")),("同范围环比",data.RealGrowth==null?"—":Rate(data.RealGrowth)));
        float top=206, plot=h-456,pitch=(left-3)/12,baseline=top+plot;
        var maximum=data.Curve.Max(t=>Math.Max(t.Nominal,t.Real));
        if(maximum<=0)maximum=1;
        Txt(host,"实际产出",15,Lichen,41,174,123,32,_ui.Bold);
        Txt(host,"名义产出",15,Gold,168,174,124,32,_ui.Bold);
        Txt(host,"金额以万洛朗计    /    选月份查看",14,Soft,293,174,left-260,32,null,Align.Right);
        Line(host,40,baseline,left-8);Line(host,40,top+plot*.5f,left-8);
        var dots=new Vector2[latest];
        for(int i=0;i<12;i++)
        {
            int m=i+1;float start=39+i*pitch;
            if(i<latest)
            {
                var current=data.Curve[i];
                float bar=plot*(float)(current.Real/maximum);
                float nominal=plot*(float)(current.Nominal/maximum);
                var tint=m==selected?Lichen:Fern;
                if(current.Missing!=0)tint=Rose;
                Mat(host,tint).At(start+pitch*.19f,baseline-bar,pitch*.62f,bar);
                dots[i]=new(start+pitch*.5f,baseline-nominal);
            }
            Btn(host,"SurveyMonth"+m,m+" 月",start,baseline+8,pitch-5,35,()=>{
                _observed=m;Refresh();
            },m==selected?Tone.Selected:Tone.Plain,14,i<latest?Ten(data.Curve[i].Real)+" 万洛朗":"尚未结清",m<=latest);
        }
        var line=host.Put(new SurveyTrace{Positions=dots,MouseFilter=MouseFilterEnum.Ignore});
        line.Fill();
        float y=baseline+61;
        Txt(host,"产业增加值    /    1027 年均价",16,Paper,42,y,left-132,38,_ui.Bold);
        if(latest==12)
            Btn(host,"SurveyAnnual","全年",left-76,y-2,108,36,()=>{_observed=0;Refresh();},selected==0?Tone.Selected:Tone.Plain);
        float offset=43;
        int k=0;
        foreach(var item in new (string Title,decimal Amount,Color Paint)[]{
            ("农业",data.Agriculture,Lichen),("工业",data.Industry,Gold),("服务业",data.Services,new Color("9caed7"))})
        {
            float sw=(left-11)*(float)(item.Amount/data.Real);
            Mat(host,item.Paint).At(offset,y+46,sw,10);
            offset+=sw;
            Txt(host,item.Title+"  "+Ten(item.Amount),16,item.Paint,42+k++*(left/3),y+62,left/3-10,33,_ui.Bold);
        }
        string tag=data.Missing>0?selected==0?"剔除补报试算，两城各缺十一月，人均只取齐报十八城。":"两城尚缺报，缺报数留空。":data.Corrected?$"补报已计回十一月，增加 {Ten(data.Correction)} 万洛朗。":"同口径可比。";
        Para(host,tag+"本表按农时独立试算，名义产出按当期价。\n"+(selected==0?"全年流量逐月加总，暂无上年同范围全年资料。":"未并入冬运订单冲击和转拨。迟报不改当时送达的原件。"),
            15,Soft,42,h-78,left-5,72);
        Mat(host,Rule).At(x-21,95,1,h-131);
        Txt(host,"城市",15,Gold,x,90,146,34,_ui.Bold);
        Txt(host,"实际产出",15,Gold,x+right*.34f,90,right*.31f,34,_ui.Bold,Align.Right);
        Txt(host,"名义产出",15,Gold,x+right*.66f,90,right*.31f,34,_ui.Bold,Align.Right);
        float step=(h-149)/20;
        for(int i=0;i<data.Cities.Length;i++)
        {
            var row=data.Cities[i];float pos=126+i*step;
            if(i%2==0)Mat(host,new Color(Dark,.58f)).At(x-4,pos,right+4,step);
            string value(decimal? v)=>v is {} val?Ten(val):"缺报";
            Color ink=!row.Reported?Rose:i==4?Gold:Paper;
            Txt(host,row.Name,14,ink,x+3,pos,right*.34f,step);
            Txt(host,value(row.Real),14,ink,x+right*.34f,pos,right*.31f,step,null,Align.Right);
            Txt(host,value(row.Nominal),14,ink,x+right*.66f,pos,right*.31f,step,null,Align.Right);
        }
    }
}

internal partial class SurveyTrace:Control
{
    internal Vector2[] Positions=[];
    public override void _Draw()
    {
        if(Positions.Length>1)DrawPolyline(Positions,Gold,2,true);
        foreach(var p in Positions)DrawCircle(p,3.5f,Gold);
    }
}
