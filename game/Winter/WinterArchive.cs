using Godot;
using Nolan.Core.Winter;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;
using static Nolan.Core.Winter.WinterTime;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    // 只在当前角色已取得的档案内关联。不从完整剧本取出未来标题、署名或场外行为。
    private static readonly string[][] FilesByTopic=[
        ["decree","priority","bank","earlyBank","reform","franchise","study"],
        ["bank","earlyBank","downgrade","interest","budgetPlan"],
        ["study","yard","route","coal","panic"],
        ["tax","taxSupport","taxVote","budgetPlan","agenda"],
        ["agenda","deal","vote","seal","reviewVote","reviewSeal","vote2","seal2","letter"],
        ["courier","letter","supplement","oswinEnd"],
        ["waitSeal","chair","prepare","petition","travel","copies","plan"],
        ["plan","expedite","probe","correction","response","refer","ilenaEnd"],
        ["visit","argument","print","network","testimony","release","karlaEnd"],
        ["diary","retainer","proof","directory","consent","directions","file","alternate","secondDesk"],
        ["secondDesk","aftercare","lunch","return","homecoming","celestinEnd"],
        ["knock","errand","shop","records","invitation","afternoon","treat","dance","weekbook"],
        ["weekbook","keys","packet","freeHour","newYear","mathildeEnd"]
    ];
    private static string? Motion(string scene)=>scene switch
    {
        "franchise"=>"franchise",
        "tax" or "taxSupport" or "taxVote"=>"tax",
        "budgetPlan"=>"annual-budget",
        "agenda" or "deal" or "vote" or "seal" or "vote2" or "seal2" or "reviewVote" or "reviewSeal"=>"winter-supplement",
        _=>null
    };
    private static int MonthOf(Reading doc)=>Date(doc.When).Year>1028?0:doc.Scene=="supplement"?11:Date(doc.When).Month;
    private static int PeriodOf(Dispatch line)=>line.Annual?0:line.Addendum?11:Date(line.At).Month;
    private int ItemsOnPage(bool reports)=>Math.Clamp((int)((H-Upper-161)/(reports?117:90)),2,7);
    private void OpenMonth(PlayerView v,int month,bool amended=false)
    {
        _entry=null;_full="reports";_monthLast=v.Reports.Length;
        int idx=Array.FindIndex(v.Reports.Reverse().ToArray(),t=>PeriodOf(t)==month && t.Addendum==amended);
        _page=Math.Max(0,idx)/ItemsOnPage(true);
        _litReport=idx<0?null:v.Reports[^(idx+1)];
        Refresh();
    }
    private Dispatch? _litReport;
    private void PaperTrail(Control mat,PlayerView v,Reading record,float split)
    {
        var topics=FilesByTopic.Where(t=>t.Contains(record.Scene)).SelectMany(t=>t).ToHashSet();
        var papers=v.Archive.Select(a=>a.Record).OfType<Reading>()
            .Where(a=>topics.Contains(a.Scene)).OrderBy(a=>a.When).ToArray();
        int center=Array.IndexOf(papers,record);
        int skip=Math.Clamp(center-2,0,Math.Max(0,papers.Length-5));
        int limit=Math.Min(papers.Length,5);
        int month=MonthOf(record);
        bool anyReport=v.Reports.Any(r=>PeriodOf(r)==month && !r.Addendum);
        bool bank=v.Role==Role.Oswin && _play.Statistics(month)!=null;
        string? motion=Motion(record.Scene);
        var rolls=motion==null || v.Role!=Role.Oswin?[]:_play.Ballots();
        bool review=record.Scene is "reviewVote" or "reviewSeal";
        int index=review?Array.FindLastIndex(rolls,r=>r.Id==motion):Array.FindIndex(rolls,r=>r.Id==motion);
        float width=Math.Min(454,split-76);
        var links=Sheet(mat,new Color(Dark,.91f),Rule,3).At(39,42,width,79+limit*47);
        Txt(links,"同案原件",17,Gold,17,10,width-146,40,_ui.Bold);
        if(papers.Length>0)Txt(links,$"{center+1}   /   {papers.Length}",15,Lichen,width-104,10,85,40,null,Godot.HorizontalAlignment.Right);
        int k=0;
        foreach(var doc in papers.Skip(skip).Take(5))
        {
            var link=Btn(links,"Related_"+doc.Scene,"",14,58+k++*47,width-28,40,()=>{
                _entry=doc;Refresh();},doc==record?Tone.Selected:Tone.Plain);
            Txt(link,Short(doc.When),14,Soft,13,1,104,38);
            Txt(link,doc.Title,16,Paper,124,1,width-171,38);
        }
        float y=42+links.Size.Y+13;
        if(anyReport)
        {
            Btn(mat,"MonthPaper",month==0?"年报原件":month+" 月原报",39,y,124,41,()=>OpenMonth(v,month));
            if(month==11 && v.Reports.Any(r=>r.Addendum))
                Btn(mat,"FollowAddendum","查补报",172,y,109,41,()=>OpenMonth(v,11,true));
        }
        if(bank)
            Btn(mat,"FollowGDP","同月产出曲线",39+width-158,y,158,41,()=>{
                _entry=null;_observed=month;_frozen=false;_full="survey";Refresh();
            });
        if(index>=0)Btn(mat,"FollowVote","查当轮唱票",39,y+53,143,41,()=>{
            _entry=null;_full="rolls";_deliberation=index;_speaker=21;Refresh();
        },Tone.Selected);
    }

    private void ReadPaper(PlayerView v,Reading record)
    {
        var mat=Sheet(_root,new Color(Dark,.98f)).Fill();
        var w=Math.Clamp(W*.534f,668,873);
        float split=W-w,x=split+47;
        Art(mat,record.Illustration,0,0,split,H);
        Shade(mat,0,H*.36f,split,H*.64f,new Color(Dark,0),new Color(Dark,.95f),true);
        PaperTrail(mat,v,record,split);
        Txt(mat,"本篇档案    /    只读回看",17,Gold,47,H-166,split-74,37,_ui.Bold);
        Txt(mat,Stamp(record.When),23,Paper,46,H-109,split-74,38,_ui.Serif);
        Mat(mat,Cream).At(split,0,w,H);
        Txt(mat,record.Source,16,Olive,x,47,w-279,42,_ui.Bold);
        Btn(mat,"PaperBack","回到上页",W-182,46,131,42,Back);
        Line(mat,x,110,w-98,Ochre);
        Txt(mat,record.Title,33,Charcoal,x,132,w-86,55,_ui.Serif);
        int pages=Passage(mat,"paper/"+record.Scene,record.Text,18,x,200,w-94,H-485,4);
        if(pages>1)LeafNav(mat,x,H-278,"PaperLeaf");
        Line(mat,x,H-227,w-98,Ochre);
        Txt(mat,record.Decision,19,Fern,x,H-208,w-94,37,_ui.Bold);
        int tiny=17;
        while(tiny>14&&ParagraphHeight(record.Receipt,tiny,w-92,2)>71)tiny--;
        Para(mat,record.Receipt,tiny,Charcoal,x,H-159,w-92,76,null,2);
        void Jump(string topic)
        {
            _entry=null;_full=topic;_page=0;_sectionIndex=0;
            if(topic=="sheet")
            {
                _drawer=record.Subject;
                if(_drawer=="tree" && _play.Planning(v.Role) is {} board)
                    _sectionIndex=Math.Max(0,Array.FindIndex(board.Tiles,t=>t.Sources.Contains(record.Scene)));
            }
            Refresh();
        }
        if(v.Sections.FirstOrDefault(s=>s.Id==record.Subject) is {} link)
            Btn(mat,"PaperTopic","转到"+link.Title,x,H-78,200,42,()=>Jump("sheet"));
        Btn(mat,"PaperReports","转到报告",x+219,H-78,164,42,()=>Jump("reports"));
        Btn(mat,"PaperList","档案目录",x+403,H-78,130,42,()=>Jump("archive"));
    }
}
