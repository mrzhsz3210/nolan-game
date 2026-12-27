using Godot;
using Nolan.Content.Winter;
using Nolan.Core.Winter;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;
using Align=Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private int _topic;
    private void ChooseIndex(int index)
    {
        _topic=Math.Clamp(index,0,WinterCatalogue.All.Length-1);Refresh();
    }
    private void TurnIndex(int direction)=>ChooseIndex((_topic/8+direction)*8);
    private void TryTopic()
    {
        var entry=WinterCatalogue.All[_topic];
        if(entry.Target=="samples"){OpenSamples();return;}
        if(entry.Target=="hearing"){OpenProceedings(true);return;}
        if(entry.Target=="negotiation"){OpenTalk();return;}
        if(entry.Target=="news"){OpenNews(LaterYears.Trial());return;}
        if(entry.Target=="pressure"){_trial="transfer";_lever["handover-sheet"]=2;ShowPage(Place.Trials);return;}
        if(entry.Target=="transfer")_lever["handover-sheet"]=0;
        if(entry.Target!="")
        {
            _trial=entry.Target;_foldedDraft=false;_trialRow=entry.Row;_trail=0;
        }
        ShowPage(Place.Trials);
    }
    private void TopicIndex()
    {
        var all=WinterCatalogue.All;
        var item=all[_topic];
        int page=_topic/8;
        int pages=(all.Length+7)/8;
        Art(_root,"Cabinet",0,0,W,H);
        Mat(_root,new Color(Dark,.91f)).Fill();
        Txt(_root,"试演目录",32,Cream,40,21,268,60,_ui.Serif);
        Fitted(_root,"按章号找入口    /    本机试验，内含分支提示和剧透",16,Lichen,255,27,W-541,48,_ui.Bold);
        Btn(_root,"ReturnIndex","返回同案对照",W-231,28,189,47,Back,Tone.Selected);
        Line(_root,41,98,W-82,Ochre);
        float x=41,y=120,h=H-203,span=W-82,sep=Math.Clamp(span*.416f,483,630);
        var list=Sheet(_root,new Color(Deep,.96f),Rule,3).At(x,y,sep,h);
        float dx=(sep-28)/pages;
        for(int i=0;i<pages;i++)
        {
            int first=i*8;
            string title=$"{first:00}–{Math.Min(first+7,all.Length-1):00}";
            Btn(list,"IndexPart"+i,title,16+dx*i,16,dx-4,40,()=>ChooseIndex(first),i==page?Tone.Selected:Tone.Plain,15);
        }
        float pitch=(h-89)/8;
        int k=0;
        foreach(var row in all.Skip(page*8).Take(8))
        {
            bool chosen=row.Number==_topic;
            var button=Btn(list,"IndexItem"+row.Number,"",16,72+pitch*k++,sep-32,pitch-5,()=>ChooseIndex(row.Number),
                chosen?Tone.Selected:Tone.Plain,16,row.Title);
            Txt(button,row.Number.ToString("00"),16,chosen?Cream:Gold,14,0,44,pitch-5,_ui.Bold);
            Fitted(button,row.Title,17,Paper,65,0,sep-231,pitch-5);
            Txt(button,row.Scope,14,chosen?Cream:Lichen,sep-159,0,113,pitch-5,null,Align.Right);
        }
        float w=span-sep-22;
        var panel=Sheet(_root,Dark,Ochre,2).At(x+sep+22,y,w,h);
        Txt(panel,$"第 {item.Number:00} 章    /    {item.Scope}",16,Lichen,26,19,w-51,35,_ui.Bold);
        Fitted(panel,item.Title,29,Gold,25,60,w-47,52,_ui.Serif);
        Line(panel,26,127,w-52,Ochre);
        float section=Math.Min(148,(h-224)/3);
        string[] labels=["从哪儿看","动手试试","核对结果"];
        string[] body=[item.Place,item.Task,item.Proof];
        for(int i=0;i<3;i++)
        {
            float top=146+i*section;
            Txt(panel,labels[i],16,Soft,26,top,94,30,_ui.Bold);
            int size=18;
            while(size>14 && ParagraphHeight(body[i],size,w-164,4)>section-7)size--;
            Para(panel,body[i],size,i==0?Gold:Paper,127,top,w-153,section-5,null,4);
        }
        string label=item.Target switch {
            ""=>"回到同案对照","hearing"=>"进入独立听证","samples"=>"打开收讫簿试算",
            "pressure"=>"对照压力下限","news"=>"查阅迟到的消息","negotiation"=>"进入危机交涉",
            "office" or "politics" or "economy"=>"看本题对照",_=>"打开对应演练"};
        if(item.Target=="")Fitted(panel,"从标题或已封卷的经历进入主案。",15,Soft,25,h-69,w-279,44);
        else Fitted(panel,"只转到相应入口，保留已有进度。",15,Soft,25,h-69,w-279,44);
        Btn(panel,"JumpIndex",label+"    ›",w-245,h-74,220,49,TryTopic,item.Target==""?Tone.Plain:Tone.Primary,17);
        Fitted(_root,"← → 翻页      ↑ ↓ 选题      Enter 打开      /      本案未启用自由模式和独立前传。",15,Soft,43,H-66,W-377,48);
        Nav(_root,W-287,H-61,246,page,pages,n=>ChooseIndex(n*8),"IndexFlip");
    }
}
