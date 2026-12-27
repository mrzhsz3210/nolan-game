using System.Collections.Immutable;
using Godot;
using Nolan.Core.Winter;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;
using Align=Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private ImmutableArray<PastScene> _conclusion;
    private LaterYears _epilogue=null!, _news=null!;
    private Place _newsFrom;
    private int _newsPage,_newsIndex,_newsMode;
    private string _newsStory="";
    private bool _missed,_cameo;

    private void ReadConclusion()
    {
        try
        {
            var shelf=_saves.Proceedings(_play.Capture().Id);
            _epilogue=_play.Later(shelf)!;
            _conclusion=_play.Postscript(shelf);
            ShowPage(Place.Later);
        }
        catch(Exception ex)when(BadFile(ex))
        {
            Confirm("本次未能读取交接卷。原件仍在。只依据这个冬天试读共同终章吗？",()=>{
                _epilogue=_play.Later()!;_conclusion=_play.Postscript();ShowPage(Place.Later);
            });
        }
    }

    private void OpenNews(LaterYears record)
    {
        _newsFrom=_screen;_newsPage=_page;_newsStory="";_missed=false;_cameo=false;
        _news=record;_newsMode=1;_newsIndex=0;
        ShowPage(Place.News);
    }
    private void ReturnFromNews()
    {
        if(_newsStory!=""){_newsStory="";Refresh();return;}
        ShowPage(_newsFrom);_page=_newsPage;
        if(_newsFrom==Place.Frozen)_sectionIndex=Array.FindIndex(_retirement!.Archive.Tiles,t=>t.Title=="冬季干线");
    }
    private static readonly string[] PostDates=["生效","夜报到","夜班","次晨","开门","第三天","第四日","来客","五十日后","验收日"];
    private long PostMinute(int which)=>which switch
    {
        0=>_news.Effective,
        1=>WinterTransfer.Time(22),2=>WinterTransfer.Time(22,15),
        3=>WinterTransfer.Time(8)+1440,4=>WinterTransfer.Time(9,30)+1440,
        5=>WinterTransfer.Time(14)+2880,6=>WinterTransfer.Time(10)+4320,
        7=>WinterTransfer.Time(11,45)+4320,8=>_news.Effective+72000,_=>_news.Effective+73440
    };
    private static string Posted(long minute)=>$"{WinterTransfer.TransferDay.AddDays((int)((minute-WinterTransfer.Midnight)/1440)):M 月 d 日}  {WinterTransfer.Clock(minute)}";
    private void SelectMoment(int index)
    {
        _newsIndex=Math.Clamp(index,0,PostDates.Length-1);_newsStory="";Refresh();
    }
    private void NewsKey(Key key)
    {
        if(_newsStory!="")
        {
            if(key is Key.Enter or Key.KpEnter or Key.Space)
            {
                if(_leaf+1<_leafCount)PageTo(_leaf+1);else ReturnFromNews();
            }
            else if(key is Key.Left or Key.Right or Key.Pageup or Key.Pagedown)
                PageTo(_leaf+(key is Key.Left or Key.Pageup?-1:1));
            return;
        }
        if(key is Key.Left or Key.Pageup)SelectMoment(_newsIndex-1);
        if(key is Key.Enter or Key.KpEnter or Key.Right or Key.Pagedown)SelectMoment(_newsIndex+1);
    }
    private void ShowNote(string key)
    {
        _newsStory=key;Refresh();
    }
    private void PostOffice()
    {
        long now=PostMinute(_newsIndex);
        var current=WinterNews.At(_news,now,_missed,_cameo);
        var works=current.Works;
        bool samples=_newsFrom==Place.Trials || _newsFrom==Place.Catalogue;
        bool trial=samples || _newsFrom==Place.Negotiation;
        Art(_root,"Station",0,0,W,H);
        Shade(_root,0,0,W,H,new Color(Dark,.93f),new Color(Dark,.77f));
        const float x=38;
        float span=W-2*x;
        Txt(_root,"迟到的消息",32,Paper,x,16,210,58,_ui.Serif);
        Fitted(_root,_news.Source+"    /    1036 年    "+Posted(now),17,Gold,260,25,W-872,44,_ui.Bold);
        Btn(_root,"MissNews",_missed?"卡拉错过号外":"卡拉赶上夜班",W-x-502,28,173,43,()=>{
            _missed=!_missed;Refresh();
        },_missed?Tone.Selected:Tone.Plain,16,"只更换她收到消息的机会，交接和正式进度保持原样。");
        Btn(_root,"Cameo",_cameo?"街头遇见他":"街头无人",W-x-319,28,157,43,()=>{
            _cameo=!_cameo;Refresh();
        },_cameo?Tone.Selected:Tone.Plain,16,"第四日来客走后，添一段街上的偶遇。");
        Btn(_root,"LeavePost","退出查阅",W-x-151,28,151,43,Back);
        Line(_root,x,88,span,Ochre);
        float dx=(span+5)/PostDates.Length;
        for(int i=0;i<PostDates.Length;i++)
        {
            int n=i;
            Btn(_root,"NewsDate"+i,PostDates[i],x+dx*i,106,dx-5,39,()=>SelectMoment(n),i==_newsIndex?Tone.Selected:Tone.Plain,16,Posted(PostMinute(n)));
        }
        float y=168,h=H-y-92,left=Math.Min(865,span*.576f),right=span-left-20;
        var panel=Sheet(_root,new Color(Deep,.96f),Ochre,2).At(x,y,left,h);
        Txt(panel,"帝国交接公报",23,Cream,23,16,241,46,_ui.Serif);
        int heard=current.Messages.Count(n=>current.Knows(n.Who));
        Txt(panel,$"本人得知    {heard} / 5",16,Lichen,left-241,18,216,43,_ui.Bold,Align.Right);
        Line(panel,22,74,left-44,Ochre);
        float pitch=(h-105)/5;
        foreach(var notice in current.Messages)
        {
            int i=(int)notice.Who;
            var person=_book.Person(notice.Who);
            float top=88+pitch*i;
            bool read=current.Knows(notice.Who),delivered=current.Arrived(notice.Who);
            float offset=(pitch-55)*.5f;
            bool late=notice.Who==Role.Karla && _missed && !read && delivered;
            string first=delivered?(i<2?"文书生效":"消息传到")+"   "+Posted(notice.Arrived):"尚未送到";
            string second=read?"本人得知   "+Posted(notice.Learned)+"   ·   "+notice.Channel:
                late?"错过头版，尚未听见消息":delivered?"此地已经有公报，本人还没听说。":"";
            Txt(panel,person.Name,18,read?Paper:Soft,23,top,113,pitch-3,_ui.Bold);
            Fitted(panel,first,16,delivered?Gold:Soft,141,top+offset,left-280,26);
            Fitted(panel,second,15,read?Lichen:Soft,141,top+offset+27,left-280,26);
            Btn(panel,"NewsRole"+i,read?"读现场  ›":"未得知",left-130,top+(pitch-40)/2,106,40,()=>ShowNote(notice.Story),
                read?Tone.Selected:Tone.Plain,16,"只见本人的一刻。",read);
            if(i<4)Line(panel,22,top+pitch,left-44);
        }
        var record=Sheet(_root,Cream,Ochre,2).At(x+left+20,y,right,h);
        var body=right-50;
        Fitted(record,"未完的冬季干线",23,Charcoal,25,17,right-216,43,_ui.Serif);
        Txt(record,$"{works.Percent:0.####} %",22,Fern,right-185,17,158,43,_ui.Bold,Align.Right);
        Mat(record,InkRule).At(25,73,body,5);
        Mat(record,Fern).At(25,73,body*(float)works.Percent/100,5);
        int font=18;
        while(font>14 && ParagraphHeight(works.Summary,font,body,3)>116)font--;
        Para(record,works.Summary,font,Charcoal,25,97,body,124,null,3);
        Line(record,25,231,body,InkRule);
        Fitted(record,"旧国策封存    /    新增工时 0    ·    未批款未付",16,InkRed,25,244,body,39,_ui.Bold);
        var statement=trial?"按同案条件核对终章资格，不授正式记录。":"时钟只在这一页试走，人物原卷仍在原来的日期。";
        Para(record,statement,16,Olive,25,290,body,54,null,3);
        if(trial)
        {
            string[] modes=["仅兄妹","五段国界","五份主线"];
            for(int i=0;i<3;i++)
            {
                int id=i;float step=(body+6)/3;
                Btn(record,"NewsGate"+i,modes[i],25+step*i,h-108,step-6,38,()=>{_newsMode=id;Refresh();},
                    _newsMode==id?Tone.Selected:Tone.Plain,15);
            }
            var gate=WinterNews.Eligibility(_news,_newsMode);
            Fitted(record,gate.TrueEnding?"可读共同终章，另解锁真结局。":gate.Common?"可读普通共同终章。":"须等另外三人封卷。",16,Fern,25,h-62,body,41,_ui.Bold);
        }
        else Fitted(record,"交接生效    "+Posted(_news.Effective),17,Fern,25,h-83,body,42,_ui.Bold);
        if(current.Cameo)Btn(_root,"NewsCameo","读街头的偶遇   ›",x,H-69,191,45,()=>ShowNote("cameo"),Tone.Selected);
        else Fitted(_root,"← → 逐时回看    /    交接以后，按原合同办理。",15,Soft,x,H-69,366,46);
        if(trial)
        {
            bool canRead=WinterNews.Eligibility(_news,_newsMode).Common;
            Btn(_root,"NewsSiblings","试读兄妹后日谈    ›",x+left-221,H-69,221,45,()=>ShowNote(_news.Letter),Tone.Selected,16,
                "以五篇已经收束为条件，试读此处境下唯一一段兄妹合写。",canRead);
        }
        Btn(_root,"NewsPrev","上一刻",W-x-323,H-69,123,45,()=>SelectMoment(_newsIndex-1),Tone.Plain,16,"",_newsIndex>0);
        Btn(_root,"NewsNext",_newsIndex==9?"回到交接时":"接到下一份    ›",W-x-188,H-69,188,45,()=>SelectMoment((_newsIndex+1)%10),Tone.Primary);
        if(_newsStory=="")return;
        var story=_book.Book.Proceedings[_newsStory];
        var firstRead=current.Messages.SingleOrDefault(n=>n.Story==_newsStory);
        var f=Newspaper("news/"+_newsStory,story.Source,firstRead!=null?Posted(firstRead.Learned):"同案试写",story.Title,story.Text,
            story.Picture,"回到查阅","LeaveNewsPage",1);
        Btn(f.Card,"ReadNews",story.Reply,33,f.Foot,f.W-66,46,Back,Tone.Selected,18);
    }
}
