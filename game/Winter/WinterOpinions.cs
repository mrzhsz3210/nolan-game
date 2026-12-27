using Godot;
using Nolan.Core.Winter;
using Nolan.Core.Winter.Politics;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;
using Align=Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private int _town=4;
    private string _poll="";
    private void OpenOpinion(int city)
    {
        _town=city<0?4:city;
        _poll="";
        OpenSheet("opinions");
    }
    private void LocalView(Control host,PlayerView v,float h,bool review)
    {
        var cities=_play.LocalOpinion(v.Role,_poll);
        var data=cities[_town];
        var width=W-80;
        float x=39,rail=Math.Clamp(width*.25f,282,370),gist=x+rail+26;
        Txt(host,"市情与换届",25,Paper,x,14,203,52,_ui.Serif);
        Txt(host,data.Name+"   /   "+data.District+"   ·   "+data.Seats+" 席",18,Gold,233,20,W-831,42,_ui.Bold);
        foreach(var key in new[]{"","official","expanded"})
        {
            var title=key==""?"现任议席":key=="official"?"试算官员互选":"试算扩大选举";
            float offset=key==""?570:key=="official"?447:301;
            Btn(host,"Poll_"+(key==""?"live":key),title,W-offset,20,key==""?113:136,41,()=>{_poll=key;Refresh();},
                key==_poll?Tone.Selected:Tone.Plain,16);
        }
        Btn(host,"CloseSheet","收起   ×",W-143,20,103,41,()=>{if(review){_full="archive";_page=0;Refresh();}else Back();});
        Line(host,x,76,width,Ochre);
        var dy=Math.Min(61,(h-144)/10);
        float item=rail/2;
        for(int i=0;i<cities.Length;i++)
        {
            int at=i;
            Btn(host,"Local"+i,cities[i].Name,x+i/10*item,99+i%10*dy,item-7,dy-6,()=>{_town=at;Refresh();},
                _town==i?Tone.Selected:Tone.Plain,16);
        }
        Txt(host,data.Loyalty!=null?"对中央忠诚   "+data.Loyalty+"   /   100":
            data.Contacts!=null?$"联系 {data.Contacts} 人    ·    发行 {data.Copies} 份    ·    {data.Risk}":"本地材料依接触范围收录",15,Gold,x+2,99+dy*10,rail+11,33);
        Mat(host,Rule).At(x+rail+6,95,1,h-124);
        float right=W-gist-39;
        float half=right*.5f;
        float top=99,step=Math.Min(39,(h-286)/10f);
        Txt(host,"居民思潮",21,Paper,gist,top,205,38,_ui.Serif);
        Txt(host,"依已知材料估算",14,Soft,gist+half-190,top,157,38,null,Align.Right);
        var ring=host.Put(new OpinionRing{Values=data.Currents,MouseFilter=MouseFilterEnum.Ignore});
        float diameter=Math.Min(half*.43f,225);
        ring.At(gist,top+step*5.8f-diameter*.5f,diameter,diameter);
        Txt(host,"全市",17,Paper,gist,top+step*5.8f-29,diameter,32,_ui.Bold,Align.Center);
        Txt(host,"100%",15,Soft,gist,top+step*5.8f-4,diameter,32,null,Align.Center);
        float side=gist+diameter+15, legend=half-diameter-26;
        for(int i=0;i<data.Currents.Length;i++)
        {
            var matter=data.Currents[i];
            float y=top+47+i*step;
            Mat(host,OpinionRing.Shades[i]).At(side,y+step/2-5,10,10);
            Txt(host,matter.Name,15,Paper,side+19,y,legend-98,step);
            Txt(host,matter.Percent.ToString("0.##")+"%",14,Soft,side+legend-85,y,76,step,null,Align.Right);
        }
        float baseX=gist+half+19,box=half-19;
        Txt(host,"市议会",21,Paper,baseX,top,176,38,_ui.Serif);
        Txt(host,_poll==""?"本届比例":"本届    /    试算换届后",15,Soft,baseX+149,top,box-156,38,null,Align.Right);
        float pace=step*10/8;
        for(int i=0;i<data.Council.Length;i++)
        {
            var current=data.Council[i];var after=_poll==""?current:data.After[i];
            var y=top+47+i*pace;
            float range=box-234;
            Txt(host,current.Name,15,Paper,baseX,y,105,pace);
            Mat(host,Dim).At(baseX+104,y+pace*.5f-5,range,10);
            Mat(host,Fern).At(baseX+104,y+pace*.5f-5,range*(float)current.Percent/100,10);
            if(_poll!="")Mat(host,Gold).At(baseX+104,y+pace*.5f+6,range*(float)after.Percent/100,3);
            string percent=current.Percent.ToString("0.##")+"%";
            if(_poll!="")percent+="  /  "+after.Percent.ToString("0.##")+"%";
            Txt(host,percent,14,_poll==""?Lichen:Gold,baseX+box-125,y,124,pace,null,Align.Right);
        }
        var cut=top+step*10+56;
        Line(host,gist,cut,right,Ochre);
        string text=_poll==""?data.Note:data.Election;
        if(text.Length==0)text="目前未取得本地新的报道。";
        Para(host,text,16,Paper,gist,cut+12,right,h-cut-43,null,2);
        Txt(host,_poll==""?"灰色表示没有明确政治倾向。联系人数、报纸发行量和选票分别统计。":
            "以当前资料另算一届，试算不会替换本案的在任议员或修改法律。",14,Soft,gist,h-41,right,32);
    }
}

internal partial class OpinionRing:Control
{
    internal PoliticalShare[] Values=[];
    internal static readonly Color[] Shades=[new("b17849"),new("5fc2af"),new("85a9e5"),new("dbb6f2"),
        new("97b455"),new("ead683"),new("4a8cce"),new("d76960"),new("b25f88"),new("859092")];
    public override void _Draw()
    {
        float angle=-Mathf.Pi/2;
        for(int i=0;i<Values.Length;i++)
        {
            float arc=Mathf.Tau*(float)(Values[i].Percent/100);
            if(arc>.006f)DrawArc(Size/2,Size.X*.356f,angle+.003f,angle+arc-.003f,64,Shades[i],Size.X*.24f,true);
            angle+=arc;
        }
    }
}
