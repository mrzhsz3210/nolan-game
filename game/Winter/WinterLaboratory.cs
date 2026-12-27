using Godot;
using Nolan.Core.Winter;
using Nolan.Core.Winter.Economy;
using Nolan.Core.Winter.Office;
using Nolan.Core.Winter.Politics;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;
using Align = Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private int[] _votes=[12,11,0,1];
    private bool? _casting;
    private void Roll(Control host,float w,float h)
    {
        Txt(host,"四十六席怎样开议",26,Paper,30,15,w-60,48,_ui.Serif);
        int type=SelectOption(host,"motion","议题",0,30,78,w-57,"普通法案","年度预算","重大修宪");
        var ballot=WinterCabinet.Division(new[]{"ordinary","budget","amend"}[type],
            _votes[0],_votes[1],_votes[2],_votes[3],_casting);
        float cell=(w-56)/4;
        string[] labels=["赞成","反对","弃权","回避"];
        for(int i=0;i<4;i++)
        {
            int id=i;
            float x=30+i*cell;
            Txt(host,labels[i],16,Soft,x,139,cell-12,32,null,Align.Center);
            void Change(int diff)
            {
                _votes[id]+=diff;_casting=null;Refresh();
            }
            Btn(host,"Minus"+id,"−",x,178,53,40,()=>Change(-1),Tone.Plain,20,"减少一席",_votes[i]>0);
            Txt(host,_votes[i].ToString(),23,Gold,x+53,177,cell-118,40,_ui.Bold,Align.Center);
            Btn(host,"Plus"+id,"＋",x+cell-65,178,53,40,()=>Change(1),Tone.Plain,20,"增加一席",_votes.Sum()<46);
        }
        void Preset(int a,int b,int c,int d)
        {
            _votes=[a,b,c,d];_casting=null;Refresh();
        }
        Btn(host,"QuorumCase","一人回避",30,245,146,38,()=>Preset(12,11,0,1));
        Btn(host,"AbstainCase","改为弃权",187,245,146,38,()=>Preset(12,11,1,0));
        Btn(host,"TieCase","两边同票",344,245,146,38,()=>Preset(23,23,0,0));
        Btn(host,"NobodyCase","全体弃权",501,245,146,38,()=>Preset(0,0,46,0));
        Txt(host,(46-_votes.Sum())+" 席缺席",16,Soft,665,245,w-716,38,null,Align.Right);
        Line(host,30,312,w-66,Ochre);
        Txt(host,$"出席   {ballot.Present}    /    开议至少   {ballot.Needed} 人",21,Gold,30,333,w-421,38,_ui.Bold);
        void Cast(bool vote){_casting=vote;Refresh();}
        Btn(host,"CastYes","决胜赞成",w-337,332,142,43,()=>Cast(true),_casting==true?Tone.Selected:Tone.Plain,16,"仅正反同票时可投",ballot.CanCast);
        Btn(host,"CastNo","决胜反对",w-180,332,142,43,()=>Cast(false),_casting==false?Tone.Selected:Tone.Plain,16,"仅正反同票时可投",ballot.CanCast);
        Para(host,ballot.Outcome,20,Paper,30,408,w-72,79);
        Para(host,ballot.Rule,16,Lichen,30,h-80,w-72,69);
    }
}


public partial class WinterGame
{
    private void BalanceSheet(Control host,float w,float h)
    {
        Txt(host,"从同一个冬天起算十年",24,Paper,27,10,w-339,45,_ui.Serif);
        Txt(host,"二十城    /    金额均为万洛朗",15,Gold,w-363,14,333,34,null,Align.Right);
        int mode=SelectOption(host,"mode","管理方式",0,28,66,w-55,"全权托管","宏观调控","全面管理");
        int shock=SelectOption(host,"shock","情景",3,28,115,w-55,"平年","缺煤","挤兑","混合冲击");
        var table=WinterMarket.Decade(new[]{"auto","assisted","full"}[mode],new[]{"calm","coal","credit","mixed"}[shock]);
        var x=new[]{26f,105,210,316,417,521,613};
        float step=(h-258)/11;
        string[] labels=["年份","经常实收","实际支出","年末现金","未偿本金","欠付","当年记录"];
        void Row(int index,string[] values)
        {
            float y=171+index*step;
            if(index%2==1)Mat(host,new Color(Dark,.52f)).At(19,y,w-39,step);
            float delta=Math.Max(0,(w-977)/8);
            for(int i=0;i<x.Length;i++)
            {
                float xx=x[i]+i*delta;
                var col=i!=0 && i!=6?Align.Right:Align.Left;
                if(i==6)xx+=18;
                Txt(host,values[i],15,index==0?Gold:i==6?Lichen:Paper,xx,y,i<6?x[i+1]-x[i]+delta-13:w-xx-20,step,
                    index==0?_ui.Bold:null,col);
            }
        }
        Row(0,labels);
        static string Money(decimal sum)=>(sum/10_000m).ToString("#,##0.###");
        int idx=0;
        foreach(var r in table.Years)Row(++idx,[r.Year.ToString(), Money(r.Income),Money(r.Expense),Money(r.Cash),
            Money(r.Debt),Money(r.Due),r.News]);
        Line(host,25,h-79,w-51,Ochre);
        Para(host,table.Note,15,Soft,27,h-66,w-55,60,null,2);
    }
}

public partial class WinterGame
{
    private readonly List<string> _projects=new();
    private void Projects(Control host,float w,float h)
    {
        var v=WinterMarket.Projects(_projects.ToArray());
        Exercise(host,w,h,_projects,"Works",new ReformView(v.Title,v.Detail,v.History,
            v.Choices.Select(t=>new ReformChoice(t.Id,t.Label)).ToArray()),false,null);
    }
    private readonly List<string> _reform=new();
    private readonly List<string> _parliament=new();
    private readonly List<string> _chancellor=new();
    private WinterJunction? _handover;
    private bool _sealed;
    private int _trail;
    private void Decrees(Control host,float w,float h)
    {
        var v=WinterOffice.Reform(_reform.ToArray());
        Exercise(host,w,h,_reform,"Cabinet",v,false,null);
    }

    private void Chancellery(Control host,float w,float h)
    {
        var v=WinterOffice.Chancellor(_chancellor.ToArray());
        if(v.Progress is {Finished:false} progress){DraftPage(host,w,h,v,progress);return;}
        Exercise(host,w,h,_chancellor,"Court",new ReformView(v.Title,v.Detail,v.History,v.Choices),v.Progress!=null ||
            _chancellor is ["votes",..] && _chancellor.Any(a=>a is "former" or "withdraw" or "chair" or "speak"),null);
    }
    private void LastParliament(Control host,float w,float h)
    {
        var ending=_sealed && _handover!=null?_handover.Original:WinterCabinet.Endings(_parliament.ToArray());
        bool automatic=!_sealed && _handover?.Record.ByPlayer==false;
        var view=new ReformView(automatic?"系统续办   /   另开一份历史":ending.Title,
            automatic?ending.Detail+"\n分歧前已办的事项照旧。此份续办只保留通关，不代授个人成就。":ending.Detail,
            ending.History, automatic||_sealed?[]:ending.Choices.Select(t=>new ReformChoice(t.Id,t.Label)).ToArray());
        Exercise(host,w,h,_parliament,"Chamber",view,ending.Route!="open"||automatic,ending);
        if(ending.CrisisTree.Length>0)
        {
            Btn(host,"PreviewBan","查阅危机树   ›",24,28,176,47,()=>{
                int active=Array.FindIndex(ending.CrisisTree,t=>t.State is "running" or "ready");
                _banIndex=Math.Max(active,0);
                Refresh();
            },Tone.Selected,17,"仅查阅各条路线和预计工期，不选定方向");
            if(_banIndex>=0)BanTree(ending.CrisisTree);
        }
    }

    private static string OfficeStory(string title,string report)
    {
        string prelude=title switch
        {
            "看守政府"=>"唱票人读完名单，走下两级台阶，问伊蕾娜要不要把这份也留在桌上。\n「留着吧。还有一张，待会儿好放在一处。」\n「殿下，下一张问的恰好相反。」\n「我知道。劳您把这两张一头朝东，一头朝西。」",
            "第十日的复核卷"=>"第十日早上，值班人来请示，复核卷和辞呈，哪一封先拆。\n伊蕾娜用手指夹住信封，把它从那一大叠案卷中抽了出来。\n「先请她过来。咱们一块儿看她写的东西。」",
            "一把空椅子"=>"秘书处送来一张更正的出席名单。赫德维希·布兰特那一行已经空了，后头的异议栏里却还写着她的名字。\n「这儿也擦去么？」\n「她哪一天撤回过？」",
            "伊蕾娜 · 待签的冬赈令"=>"「您签在这儿，殿下。」\n签名的地方留得很宽。伊蕾娜把纸往回翻了一页，白榆人的姓名全挤在一块儿，谁来作最后的决定，只有小小的一行。",
            "奥斯温 · 收到拒签"=>"奥斯温把纸翻过来，背面也没有。他知道她一向把名字签在哪儿。\n「回话呢？」\n「就在您手上，陛下。」",
            _=>""
        };
        return prelude==""?report:prelude+"\n\n"+report;
    }
    private void Exercise(Control host,float w,float h,List<string> path,string art,ReformView v,bool locked,EndingWorkshop? ending)
    {
        float left=w*.32f,x=left+29;
        Art(host,art,1,1,left-1,h-2);
        Shade(host,0,0,left,h,new Color(Dark,.12f),new Color(Dark,.94f),true);
        int pages=Math.Max(1,(v.History.Length+4)/5);
        if(InExercise)TrialButtons(host,left,_trial=="mandate"?85:24);
        _trail=Math.Clamp(_trail,0,pages-1);
        int skip=Math.Max(0,v.History.Length-(_trail+1)*5);
        int size=Math.Min(5,v.History.Length-_trail*5);
        Txt(host,"已走过的选择",16,Gold,24,h-290,left-42,41,_ui.Bold);
        for(int i=0;i<size;i++)
        {
            var caption=(skip+i+1).ToString("00")+"    "+v.History[skip+i];
            var desc=Txt(host,caption,15,Paper,23,h-242+i*35,left-36,34);
            if(_ui.Body.GetStringSize(caption,Align.Left,-1,15).X>left-36)
            {
                desc.MouseFilter=MouseFilterEnum.Stop;desc.TooltipText=caption;
            }
        }
        if(size==0)Para(host,"各情景另立档案，互不影响。",15,Paper,24,h-239,left-44,135);
        if(pages>1)Nav(host,22,h-61,left-45,pages-1-_trail,pages,i=>{_trail=pages-1-i;Refresh();},"Trace");
        Txt(host,v.Title,23,Paper,x,20,w-x-40,45,_ui.Serif);
        Line(host,x,79,w-x-32,Ochre);
        float start=Math.Min(h-269,270);
        int font=17;
        while(font>14 && ParagraphHeight(v.Detail,font,w-x-36,4)>start-102)font--;
        Para(host,v.Detail,font,Paper,x,99,w-x-36,start-101,null,4);
        bool pause=_trial=="mandate" && path.SequenceEqual(["rail","start"]) ||
            _trial=="ministry" && v.Title is "布兰特没有收回意见" or "第十日的复核卷" or "一把空椅子" ||
            _trial=="confidence" && v.Title is "看守政府" or "当场免职" ||
            _trial=="chancellor" && v.Title is "伊蕾娜 · 待签的冬赈令" or "奥斯温 · 收到拒签";
        if(pause)
        {
            Btn(host,"OpenDraft","回到待答事项   ›",x,start,w-x-35,46,()=>{_foldedDraft=false;Refresh();},Tone.Primary,18);
            if(!_foldedDraft)
            {
                string context=_trial switch{"confidence"=>"议会问责","ministry"=>"内阁人事","chancellor"=>"冬赈复核令",_=>"三城铁路会谈"};
                string date=_trial=="mandate"?"1033 年 11 月 22 日    09:00":"白榆冬赈    /    另案推演";
                string caption=InExercise?"F5 存演练档一    /    F9 读取":"现场决定只在本次演练生效";
                var copy=OfficeStory(v.Title,v.Detail);
                var f=Newspaper("hearing/"+_trial+path.Count,context,date,v.Title,copy,art,"暂放案头","HideDraft",v.Choices.Length,caption);
                _draftPopup=true;DraftChoices(f,v.Choices);
            }
        }
        int action=0;
        foreach(var option in pause?Array.Empty<ReformChoice>():v.Choices)
        {
            if(_trial=="mandate" && option.Id=="rail")
            {
                Btn(host,"Decide_rail",option.Label,22,22,left-44,45,()=>RecordStep("rail"),Tone.Selected,16);continue;
            }
            Btn(host,"Decide_"+option.Id,option.Label,x,start+51*action++,w-x-35,42,()=>{
                _foldedDraft=false;_notice="";path.Add(option.Id);_trail=0;Refresh();
            });
        }
        if(ending is {Closed:true} && !_sealed)
        {
            Txt(host,"旧分支封存。要从签署前另开一份历史吗？",16,Gold,x,start,w-x-28,40,_ui.Bold);
            void Carry(bool auto)
            {
                _handover=WinterJunction.Continue(path.ToArray(),auto);
                path.Clear();path.AddRange(_handover.Continued);_trail=0;Refresh();
            }
            Btn(host,"Direct","亲自回到分歧前",x,start+57,225,45,()=>Carry(false));
            Btn(host,"ByProxy","交给系统续办",x+242,start+57,213,45,()=>Carry(true),Tone.Selected);
        }
        else if(v.Choices.Length==0)Txt(host,_sealed?"旧分支    /    议事录已封存":"本次演练结束。",19,Gold,x,start,w-x-28,47,_ui.Bold);
        Btn(host,"TakeBack","退回一步",x,h-69,142,40,()=>{path.RemoveAt(path.Count-1);_trail=0;Refresh();},
            Tone.Plain,16,"只供演练使用",path.Count!=0 && !locked && !pause && !(_trial=="mandate" && path[0]=="rail" && path.Count>2) && !(_trial=="confidence" && path.Contains("vote")));
        Btn(host,"RestartDecree","另选起点",x+156,h-69,146,40,()=>{
            if(ending!=null){_handover=null;_sealed=false;}
            _foldedDraft=false;path.Clear();_trail=0;Refresh();
        },Tone.Selected);
        if(ending!=null && _handover!=null)
            Btn(host,"AlternateEnd",_sealed?"回到续办分支":"回看原结局",x+318,h-69,166,40,()=>{
                _sealed=!_sealed;_trail=0;Refresh();});
    }
}
