using Godot;
using Nolan.Game.Interface;
using Nolan.Core.Winter;
using static Nolan.Game.Interface.Ui;
using static Nolan.Core.Winter.WinterTime;
using Align=Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private int _deliberation,_speaker;
    private void OpenRolls()
    {
        var votes=_play.Ballots();
        if(votes.Length==0){Warning("还没有已唱票的议案。");return;}
        int relief=Array.FindLastIndex(votes,t=>t.Id=="winter-supplement");
        _deliberation=relief<0?votes.Length-1:relief;
        _speaker=21;
        OpenSheet("rolls");
    }
    private void DivisionRecords(Control host,float h,bool review,PlayerView v)
    {
        var records=_play.Ballots();
        _deliberation=Math.Clamp(_deliberation,0,records.Length-1);
        var current=records[_deliberation];
        var seat=current.Seats[_speaker];
        float x=36,rail=Math.Clamp(W*.22f,266,382);
        float right=Math.Clamp(W*.264f,314,421),mid=W-x*2-right-rail;
        var y=89;
        Txt(host,"议事录",26,Paper,x,11,rail-23,56,_ui.Serif);
        Txt(host,current.Title+"    /    "+current.Version,22,Paper,x+rail+8,15,mid+right-182,45,_ui.Serif);
        Btn(host,"CloseSheet","回到上页",W-156,20,118,40,()=>{
            _full=review?"archive":"sheet";_drawer="vote";_page=0;Refresh();
        });
        Line(host,x,73,W-x*2,Ochre);
        int n=0;
        float dy=Math.Min(70,(h-135)/records.Length);
        foreach(var record in records)
        {
            int i=n++;
            var tab=Btn(host,"Session"+i,"",x,y+i*dy,rail-18,dy-6,()=>{_deliberation=i;Refresh();},
                _deliberation==i?Tone.Selected:Tone.Plain);
            Txt(tab,record.Title,16,Paper,14,3,rail-51,dy*.49f,_ui.Bold);
            Txt(tab,Short(record.Day*Day)+"     /    "+record.Outcome,14,Soft,14,dy*.49f,rail-47,dy*.43f);
        }
        Txt(host,"按表决日与轮次分别保留",14,Soft,x,h-49,rail-19,32);
        float cx=x+rail;
        var room=Mat(host,new Color(Dark,.85f),Rule,2).At(cx,y,mid,h-y-29);
        float height=h-y-29;
        int Yes(string verdict)=>current.Seats.Count(s=>s.Vote==verdict);
        Txt(room,$"赞成   {Yes("赞成")}        反对   {Yes("反对")}        弃权   {Yes("弃权")}        缺席   {Yes("缺席")}",
            17,Gold,6,17,mid-12,40,_ui.Bold,Align.Center);
        int serial=0;
        float outer=Math.Min(mid*.46f,height-193);
        for(int row=0;row<4;row++)
        {
            int total=new[]{8,10,13,15}[row];
            float radius=outer*(.402f+.196f*row);
            for(int i=0;i<total;i++)
            {
                int index=serial++;
                var deputy=current.Seats[index];
                var offset=Vector2.Left.Rotated((float)(i+.5)*Mathf.Pi/total)*radius;
                var origin=new Vector2(mid/2,81+outer)+offset;
                var dot=Btn(room,"Bench"+deputy.Number,deputy.Number.ToString(),origin.X-17,origin.Y-17,34,34,
                    ()=>{_speaker=index;Refresh();},_speaker==index?Tone.Primary:Tone.Plain,14,
                    deputy.Name+"   /   "+deputy.Party+"   /   "+deputy.Vote);
                Color tone=deputy.Vote switch{"赞成"=>Fern,"反对"=>new Color("874635"),"弃权"=>Ochre,_=>Dim};
                dot.AddThemeStyleboxOverride("normal",Box(tone,_speaker==index?Gold:tone,16));
                dot.AddThemeStyleboxOverride("hover",Box(tone.Lightened(.15f),Paper,16));
                dot.AddThemeColorOverride("font_color",Paper);dot.AddThemeColorOverride("font_hover_color",Paper);
                if(_speaker==index)
                {
                    var selected=Box(tone,Gold,16);
                    selected.SetBorderWidthAll(3);
                    dot.AddThemeStyleboxOverride("normal",selected);
                }
            }
        }
        Txt(room,current.Outcome,20,Gold,mid/2-64,outer+12,128,41,_ui.Serif,Align.Center);
        string cast=current.Casting is {} yes?"御前决胜票   ·   "+(yes?"赞成":"反对"):
            current.Outcome=="待决胜"?"御前尚未决胜":"无御前决胜票";
        Line(room,25,height-108,mid-51);
        Txt(room,cast,17,Paper,20,height-91,mid-40,36,_ui.Bold,Align.Center);
        Txt(room,"点选席号查看当轮的投票记录",15,Soft,20,height-51,mid-40,32,null,Align.Center);
        float dx=cx+mid+24,dw=right-24;
        Txt(host,$"第 {seat.Number} 席    /    {seat.Kind}",16,Lichen,dx,y+15,dw,35,_ui.Bold);
        Txt(host,seat.Name,24,Paper,dx,y+66,dw,43,_ui.Serif);
        Txt(host,seat.District,17,Soft,dx,y+119,dw,34);
        Line(host,dx,y+171,dw,Ochre);
        Txt(host,seat.Party+"    /    "+seat.Conviction,16,Paper,dx,y+193,dw,32);
        Txt(host,"本轮    "+seat.Vote,21,seat.Vote=="反对"?Red:Gold,dx,y+254,dw,43,_ui.Bold);
        Para(host,seat.Confirmed?"唱票前已有本案的保证。":"按议事录登记，未见本案事先保证。",16,Soft,dx,y+310,dw,74);
        // 只关联手头的来文，重审记录不借用后来的签押。
        int round=records.Take(_deliberation+1).Count(t=>t.Id==current.Id);
        var paper=v.Archive.Select(p=>p.Record).OfType<Reading>().FirstOrDefault(doc=>
            Motion(doc.Scene)==current.Id && doc.When/Day<=current.Day &&
            (current.Id!="winter-supplement" || round==1 && doc.Scene is not ("reviewVote" or "reviewSeal")
                || round==2 && doc.Scene is "reviewVote" or "reviewSeal"));
        if(paper!=null)
            Btn(host,"VoteDocument","关联原件    /    "+paper.Title,dx,h-117,dw,40,()=>{_entry=paper;Refresh();},Tone.Plain,15);
        Txt(host,"试排名册    /    当届 46 席",14,Dull,dx,h-68,dw,33);
    }
}
