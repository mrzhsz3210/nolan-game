using Godot;
using Nolan.Core.Winter;
using Nolan.Game.Interface;
using static Nolan.Core.Winter.WinterTime;
using static Nolan.Game.Interface.Ui;
using Align = Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private static readonly Color InkRule=new("ad966c"),InkRed=new("844d38");
    private string _zoomPlate="";
    private void SeePicture()
    {
        var shade=Sheet(_root,new Color(Dark,.965f)).Fill();
        var texture=_pictures[_zoomPlate];
        float scale=Math.Min((W-90)/texture.GetWidth(),(H-110)/texture.GetHeight());
        float w=scale*texture.GetWidth(),h=scale*texture.GetHeight(),x=(W-w)/2,y=(H-64-h)/2;
        Mat(shade,Charcoal,Gold).At(x-5,y-5,w+10,h+10);
        Art(shade,_zoomPlate,x,y,w,h);
        Btn(shade,"ClosePlate","回到原页    /    Esc",W/2-109,H-66,218,45,Back,Tone.Selected,17);
    }
    private readonly record struct Folio(Panel Card,float W,float H,float Foot);
    // 主地图与街区保留在原位，整张纸只挡住输入。各窗共用抬头、版心、插画与下方的答复区。
    private Folio Newspaper(string key,string context,string date,string title,string copy,string art,
        string close,string closeId,int replies,string caption="",bool preview=false,bool budget=false)
    {
        float w=Math.Min(W*.842f,1210),pitch=H>836?60:51;
        float bottom=30+pitch*replies;
        float pad=33;
        float picture=Math.Clamp(w*.316f,334,410),artX=w-pad-picture;
        float textW=artX-pad-29;
        int size=H>836?20:19,leading=4;
        float height=ParagraphHeight(copy,size,textW-10,leading);
        bool portrait=art is "Mathilde" or "Bakery";
        float maxH=Math.Min(H-58,849);
        float h=Math.Clamp(Math.Max(height+156,portrait?555:444)+bottom,Math.Min(maxH,539),maxH);
        float foot=h-bottom;
        var screen=Sheet(_root,new Color(Dark,.74f)).Fill();
        float x=(W-w)/2,y=(H-h)/2;
        Mat(screen,new Color("060f15af"),default,3).At(x+9,y+11,w+2,h+1);
        var card=Sheet(screen,Cream,Ochre,1).At(x,y,w,h);
        Mat(card,Clear,new Color("c0a578")).At(7,7,w-14,h-14);
        Line(card,pad,63,w-2*pad,InkRule);
        Line(card,pad,66,w-2*pad,InkRule);
        Txt(card,"白 榆 冬 赈",17,Fern,pad,18,122,35,_ui.Bold);
        Mat(card,InkRule).At(pad+123,26,1,22);
        Txt(card,context,16,Olive,pad+144,18,w-743,35,_ui.Bold);
        Txt(card,date,16,InkRed,w-562,17,388,37,_ui.Serif,Align.Right);
        Btn(card,closeId,close,w-154,18,121,35,Back,Tone.Plain,15,"收起此页   Esc");
        Txt(card,title,34,Charcoal,pad-1,74,textW+3,58,_ui.Serif);
        int pages=Passage(card,key,copy,size,pad,143,textW,foot-151,leading);
        float bottomY=foot-20;
        if(pages>1)
        {
            bottomY-=43;
            LeafNav(card,artX+(picture-271)/2,bottomY);
            bottomY-=9;
        }
        if(budget)
        {
            bottomY-=43;
            Btn(card,"PreviewBudget","十月试算    /    查阅分项表    ›",artX,bottomY,picture,42,()=>{_budgetOpen=true;Refresh();},Tone.Selected,17);
            bottomY-=10;
        }
        if(preview)
        {
            bottomY-=43;
            Btn(card,"PreviewTax","逐城试算    /    修订条款    ›",artX,bottomY,picture,42,()=>OpenTax(),Tone.Selected,17);
            bottomY-=10;
        }
        if(caption!="")
        {
            bottomY-=33;
            Txt(card,caption,15,Olive,artX,bottomY,picture,32,null,Align.Center);
        }
        const float ay=86;
        Mat(card,Clear,Ochre).At(artX-3,ay-3,picture+6,bottomY-ay+6);
        Art(card,art,artX,ay,picture,bottomY-ay);
        var expand=Btn(card,"ExpandPlate","",artX,ay,picture,bottomY-ay,()=>{_zoomPlate=art;Refresh();},Tone.Subtle,16,"放大插图");
        expand.AddThemeStyleboxOverride("hover",Box(new Color("ffffff09"),Gold,0));
        expand.AddThemeStyleboxOverride("pressed",Box(new Color(Dark,.08f),Gold,0));
        Line(card,pad,foot-11,w-2*pad,InkRule);
        return new(card,w,h,foot);
    }
    private void Decision(PlayerView v,SceneView e)
    {
        var p=_book.Person(v.Role);
        string place=v.Week && !v.Offstage?Where(e):e.Heading;
        string caption=v.Offstage?"此刻，决定权在场内的人手上。":v.Week?
            p.Name+"    /    "+Period(v.Minute):p.Full+"     /     "+p.Position;
        var f=Newspaper("event/"+e.Id,place,Stamp(v.Minute),e.Title,e.Body,e.Picture,
            v.Week?"回到街区":"暂放案头","HideQuestion",e.Choices.Length,caption,e.Id=="tax",e.Id=="budgetPlan");
        var serial=_play.Capture().Serial;
        DecisionButtons(f,e,"Pick_",id=>Pick(e.Id,id,serial));
    }
    private void DecisionButtons(Folio f,SceneView e,string prefix,Action<string> choose,string current="")
    {
        int i=0;
        float pitch=(f.H-f.Foot-30)/e.Choices.Length,w=f.W-66;
        foreach(var c in e.Choices)
        {
            float hh=pitch-6;
            var opt=Btn(f.Card,prefix+c.Id,"",33,f.Foot+i*pitch,w,hh,
                ()=>choose(c.Id),c.Id==current?Tone.Selected:Tone.Plain,16,c.Allowed?c.Detail:c.Reason,c.Allowed);
            var main=c.Allowed?Gold:Dull;
            Mat(opt,c.Allowed?Ochre:InkRed).At(0,0,4,hh);
            Txt(opt,c.Allowed?Numerals[i]:"×",18,main,9,0,43,hh,_ui.Roman,Align.Center);
            float titleWidth=Math.Max(196,_ui.Bold.GetStringSize(c.Label,Align.Left,-1,18).X+12);
            Txt(opt,c.Label,18,c.Allowed?Paper:Dull,58,0,titleWidth,hh,_ui.Bold);
            string detail=c.Allowed?c.Detail:c.Reason;
            float available=w-titleWidth-92;
            int fs=16;
            while(fs>13 && _ui.Body.GetStringSize(detail,Align.Left,-1,fs).X>available)fs--;
            Txt(opt,detail,fs,c.Allowed?Soft:Red,w-available-22,0,available,hh,null,Align.Right);
            i++;
        }
    }

    private void Setting(string art)
    {
        Art(_root,art,0,0,W,H);
        Shade(_root,0,0,W,H,new Color(Dark,.25f),new Color(Dark,.61f));
    }
    private void Before()
    {
        bool opening=_screen==Place.Before, court=_screen==Place.Transfer;
        var pages=opening?_book.Book.Prologue:court?CourtPages:_conclusion;
        string section=opening?"玛蒂尔德·魏斯    /    序章":court?_book.Person(_archiveRole).Full+"    /    交接推演":"共同终章    /    "+_epilogue.Source;
        var p=pages[_page];
        Setting(court?"Chamber":opening?"Home":"Elm");
        string proceed=_page+1==pages.Length?opening?"回到这个冬天":court?(_archiveRole==Role.Oswin?"回看交接时的发展树":"展开新君的任务树"):"回到国界":
            court && _page==0?(_archiveRole==Role.Oswin?"展开退位国策":"接阅退位文书"):"翻到下一页";
        var f=Newspaper(_screen+"/"+_page,section,opening?"温特家    /    前史":p.Date,p.Title,court && _page==1?p.Text+"\n"+OldEcho():p.Text,p.Picture,
            opening?"回到国界":court?"退出推演":"回到合卷","Back",1);
        bool prev=_page>(court?1:0);
        bool skip=opening && _page+1<pages.Length || court && _page==1;
        float left=33;
        if(prev)
        {
            Btn(f.Card,"IntroPrev","上一页",left,f.Foot,128,45,()=>{_page--;Refresh();});
            left+=139;
        }
        if(_screen==Place.Later)
        {
            Btn(f.Card,"ReviewPost","迟到的消息",left,f.Foot,144,45,()=>OpenNews(_epilogue),Tone.Plain,16,"对照交接与三个当事人得知的时刻");
            left+=155;
        }
        if(skip)
        {
            if(opening)
            {
                Btn(f.Card,"FastIntro","快进到交接钥匙",left,f.Foot,174,45,()=>{_page=pages.Length-1;Refresh();});
                left+=185;
                Btn(f.Card,"SkipIntro","跳过序章",left,f.Foot,141,45,()=>OpenRole(Role.Mathilde,true));
            }
            else Btn(f.Card,"SkipRest","快进尾声",left,f.Foot,141,45,OpenAfterTransfer);
            left+=152;
        }
        Btn(f.Card,"IntroNext",proceed+"    ›",left,f.Foot,f.W-left-33,45,IntroNext,Tone.Selected,18);
        if(opening)Txt(f.Card,p.Date,15,InkRed,33,f.H-34,300,26,_ui.Serif);
        Txt(f.Card,$"第  {_page+1}  /  {pages.Length}  页",14,Olive,34,f.H-32,f.W-68,24,null,Align.Right);
    }

    private void CaseEnding(bool together)
    {
        var person=_book.Person(_play.Capture().Finished[^1].Role);
        var ending=together?_play.Chorus():_play.LastEnding();
        Setting("Elm");
        var f=Newspaper("result/"+person.Id+together,together?"五段国界    /    同一份历史":person.Full+"    /    本篇封卷",
            "1029 年 1 月    /    试演",ending.Title,ending.Body,together?"Elm":person.Painting,
            "回到国界","Back",1,"本卷仅记录试演进度");
        bool next=!together&&_play.Complete;
        float row=f.Foot,x=33;
        int count=together?6:person.Id==Role.Ilena?6:4;
        float baseWidth=(f.W-66-(count-1)*10)/(count+.45f);
        void Option(string id,string title,Action go,Tone tone=Tone.Plain,bool wide=false)
        {
            float w=baseWidth*(wide?1.45f:1);
            Btn(f.Card,id,title,x,row,w,45,go,tone,17);
            x+=w+10;
        }
        Option("ToBorder",next?"五人合卷":"回到国界",()=>ShowPage(next?Place.Chorus:Place.Borders),Tone.Selected,true);
        if(!together)Option("Life","人物生涯",()=>OpenCareer(person.Id));
        Option("Read","回看本篇",()=>ReadRole(person.Id));
        Option("Fork","另开分支",()=>OpenFork(person.Id));
        if(!together && person.Id==Role.Ilena)Option("Morning","元旦的白榆    ›",OpenMorning,Tone.Primary);
        if(together)Option("Trials","同案对照",OpenTrials);
        if(together || person.Id==Role.Ilena)Option("AidReview","冬赈复盘",OpenAidReview,Tone.Selected);
        if(together)Option("Afterword","多年以后    ›",ReadConclusion,Tone.Selected);
    }
}
