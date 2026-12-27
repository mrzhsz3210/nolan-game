using Godot;
using Nolan.Core.Winter.Politics;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;
using Align = Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private int _banIndex=-1;
    private void BanTree(BanNode[] nodes)
    {
        var host=Sheet(_root,Dark).Fill();
        Txt(host,"取缔令    /    危机国策",28,Paper,42,24,W-340,58,_ui.Serif);
        Btn(host,"CloseBan","回到议场",W-199,28,152,47,Back,Tone.Plain,17);
        Line(host,42,98,W-84,Ochre);
        string[] directions=["return","local","chair"];
        int days=nodes.Where(t=>t.Route=="" || t.Route==directions[0]).Sum(t=>t.Days);
        float w=W*.62f,x=41,step=(H-219)/6,bw=(w-40)/3;
        float Y(int index)=>141+step*index;
        float left=w+75;
        float right=W-left-42;
        float xcenter=x+w/2;
        float bH=step-23;
        Mat(host,Ochre).At(xcenter,Y(0),1,5*step);
        for(int i=0;i<3;i+=2)
        {
            float mid=x+i*(bw+20)+bw/2,y=Y(1)-12,end=Y(5)-12;
            Mat(host,Ochre).At(mid,y,1,end-y);
            Mat(host,Ochre).At(Math.Min(mid,xcenter),y,Math.Abs(mid-xcenter),1);
            Mat(host,Ochre).At(Math.Min(mid,xcenter),end,Math.Abs(mid-xcenter),1);
        }
        int index=Math.Clamp(_banIndex,0,nodes.Length-1);
        static string State(BanNode tile)=> tile.State switch
        {
            "running"=>"办理","ready"=>"可选","done"=>"已成","locked"=>"锁定",_=>"待办"
        };
        for(int j=0;j<nodes.Length;j++)
        {
            var t=nodes[j];int id=j;
            int col=string.IsNullOrEmpty(t.Route)?1:Array.IndexOf(directions,t.Route);
            var shade=t.State=="locked"?Dull:Paper;
            var button=Btn(host,"BanNode"+j,"",x+col*(bw+20),Y(t.Step),bw,bH,
                ()=>{_banIndex=id;Refresh();},j==index?Tone.Selected:t.State=="running"?Tone.Warning:Tone.Plain,16,
                $"仅查阅    /    {State(t)}");
            Txt(button,t.Name,16,shade,13,0,bw-95,bH,_ui.Bold);
            Txt(button,$"{t.Days} 日",15,Gold,bw-78,0,62,bH,null,Align.Right);
        }
        var item=nodes[index];
        var pane=Sheet(host,Tint,Ochre,3).At(left,140,right,H-235);
        Txt(pane,"只读     /     "+State(item),16,Lichen,29,22,right-58,36,_ui.Bold);
        Txt(pane,item.Name,25,Paper,26,73,right-54,51,_ui.Serif);
        Line(pane,28,138,right-58,Ochre);
        var details=$"本段 {item.Days} 日\n{item.Description}\n\n{item.Effect}";
        int font=18;
        while(font>14 && ParagraphHeight(details,font,right-57,5)>H-422)font--;
        Para(pane,details,font,Paper,29,161,right-57,H-422,null,5);
        Txt(host,$"每条路线共 {days} 日，含首尾。点任一项只查阅，回议场选定方向才锁定。",17,Soft,43,H-78,W-96,42);
    }
}
