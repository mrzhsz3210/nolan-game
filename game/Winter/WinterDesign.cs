using Godot;
using Nolan.Core.Winter;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;
using Align = Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private static Panel Mat(Control host,Color color,Color border=default,int radius=0)
        => Ui.Panel(host,color,border,radius);
    private Label Txt(Control host,string text,int size,Color color,float x,float y,float w,float h,
        Font? face=null, Align align=Align.Left)
    {
        var label=_ui.Text(host,text,size,color,face,align).At(x,y,w,h);
        label.ClipText=true;
        return label;
    }
    // 存档名称和批注由玩家填写。按实际字宽排版，必要时悬停查全名，避免截断组合字。
    private void Fitted(Control host,string text,int size,Color color,float x,float y,float w,float h,
        Font? face=null,int min=14)
    {
        var font=face??_ui.Body;
        bool Fits(string value)=>font.GetStringSize(value,Align.Left,-1,size).X<=w-2;
        while(size>min && !Fits(text))size--;
        if(Fits(text)){Txt(host,text,size,color,x,y,w,h,face);return;}
        var offsets=System.Globalization.StringInfo.ParseCombiningCharacters(text);
        int lo=0,hi=offsets.Length;
        while(lo+1<hi)
        {
            int mid=(lo+hi)/2;
            if(Fits(text[..offsets[mid]]+"…"))lo=mid;else hi=mid;
        }
        var label=Txt(host,text[..offsets[lo]]+"…",size,color,x,y,w,h,face);
        label.MouseFilter=MouseFilterEnum.Stop;
        label.TooltipText=text;
    }
    private Label Para(Control host,string text,int size,Color color,float x,float y,float w,float h,
        Font? face=null,int leading=4)
    {
        var t=Txt(host,text,size,color,x,y,w,h,face);
        t.AutowrapMode=TextServer.AutowrapMode.WordSmart;
        t.VerticalAlignment=VerticalAlignment.Top;
        t.AddThemeConstantOverride("line_spacing",leading);
        t.AddThemeConstantOverride("paragraph_spacing",3);
        return t;
    }
    private Button Btn(Control host,string name,string text,float x,float y,float w,float h,Action click,
        Tone tone=Tone.Plain,int size=16,string hint="",bool enabled=true)
    {
        var b=_ui.Button(host,name,text,hint,click,tone,size).At(x,y,w,h);
        b.Disabled=!enabled;
        b.FocusMode=FocusModeEnum.None;
        b.ClipText=true;
        b.MouseDefaultCursorShape=enabled ? CursorShape.PointingHand : CursorShape.Arrow;
        var pair=tone switch
        {
            Tone.Primary => (Gold,Gold,Dark,new Color("f9dfa6")),
            Tone.Subtle => (Clear,Clear,Paper,Dim),
            Tone.Selected => (Fern,Lichen,Paper,new Color("357767")),
            Tone.Warning => (new Color("63362e"),Rose,Paper,new Color("80493d")),
            _ => (Tint,new Color("50656b"),Paper,new Color("29444d"))
        };
        b.AddThemeStyleboxOverride("normal",Box(pair.Item1,pair.Item2,2));
        b.AddThemeStyleboxOverride("hover",Box(pair.Item4,tone==Tone.Primary?Paper:Gold,2));
        b.AddThemeStyleboxOverride("pressed",Box(pair.Item4.Darkened(.13f),Gold,2));
        b.AddThemeStyleboxOverride("disabled",Box(new Color("152831"),new Color("31444b"),2));
        b.AddThemeColorOverride("font_color",pair.Item3);
        b.AddThemeColorOverride("font_hover_color",pair.Item3);
        return b;
    }
    private void Line(Control c,float x,float y,float w,Color? color=null)
        => Mat(c,color??Rule).At(x,y,w,1);

    private void Art(Control host,string name,float x,float y,float width,float height)
    {
        if(!_pictures.TryGetValue(name,out var texture))
        {
            texture=GD.Load<Texture2D>($"res://Winter/Art/{name}.png");
            _pictures[name]=texture;
        }
        host.Put(new TextureRect {
            Texture=texture,MouseFilter=MouseFilterEnum.Ignore,
            StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered,
            ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize
        }).At(x,y,width,height);
    }
    private static void Shade(Control host,float x,float y,float w,float h,Color start, Color end,bool vertical=false)
    {
        var g=new GradientTexture2D{Gradient=new Gradient {Colors=[start,end]}, Width=vertical?2:256,
            Height=vertical?256:2,FillFrom=Vector2.Zero,FillTo=vertical?Vector2.Down:Vector2.Right};
        host.Put(new TextureRect{Texture=g, MouseFilter=MouseFilterEnum.Ignore,
            ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize}).At(x,y,w,h);
    }

    private void Cover()
    {
        bool resume=_saves.Has("resume");
        var x=W*.073f;
        Art(_root,"Elm",0,0,W,H);
        Shade(_root,0,0,W*.69f,H,new Color(Dark,.91f),new Color(Dark,0));
        Shade(_root,0,H*.58f,W,H*.42f,new Color(Dark,0),new Color(Dark,.92f),true);
        _root.Put(new Snow{MouseFilter=MouseFilterEnum.Ignore}).Fill();
        float y=H*.19f;
        _root.Put(new CompassArt{MouseFilter=MouseFilterEnum.Ignore}).At(x-4,y-50,64,64);
        Txt(_root,"道 阻 且 长",25,Gold,x+79,y-39,250,40,_ui.Serif);
        Line(_root,x+237,y-19,113,Ochre);
        Txt(_root,"白榆冬赈",84,Paper,x-5,y+21,670,115,_ui.Serif);
        Txt(_root,"WEISSULMEN      /      WINTER    1028",16,Gold,x+3,y+144,520,26,_ui.Roman);
        Para(_root,"清册上的人都领到了。\n那么，门外排队的是谁？",23,Paper,x+2,y+206,520,101,null,8);
        float row=H-196;
        Btn(_root,"Start",resume?"继续游戏":"开始试演",x,row,220,55,
            ()=>{if(resume)LoadSlot("resume");else StartNew();},Tone.Primary,20);
        if(resume) Btn(_root,"NewHistory","新历史",x+236,row,142,55,
            ()=>Confirm("从奥斯温另开一份历史。上一次的继续进度会自动留档。",()=>{if(KeepResume(out var damaged)){StartNew();if(damaged)Warning(BrokenResume);}}),Tone.Plain,17);
        Btn(_root,"Load","读取存档",x+(resume?394:236),row,148,55,()=>OpenSlots("manual"),Tone.Plain,17);
        Btn(_root,"Trials","同案对照",x-15,row+67,112,37,()=>OpenTrials(),Tone.Subtle,16,"独立对照，含结果和剧透");
        Btn(_root,"Origin","试演组  ·  "+new[]{"甲","乙","丙"}[_origin],x+110,row+67,136,37,()=>{_origin=(_origin+1)%3;Refresh();},Tone.Subtle,16,
            "另开历史时更换名册遗漏的起因。甲、乙、丙各有一种，须调查才能确认。");
        Btn(_root,"Seen","已见结局",x+265,row+67,100,37,()=>ShowPage(Place.Collection),Tone.Subtle,16);
        Btn(_root,"Guide","试演指引",x+380,row+67,100,37,()=>ShowPage(Place.Guide),Tone.Subtle,16,"怎样开始、查证与重玩    F1");
        Btn(_root,"Quit","退出",x+495,row+67,70,37,()=>GetTree().Quit(),Tone.Subtle,16);
        Txt(_root,"诺岚帝国     /     五人同案试演    ·    剧情与数值仅供验证",14,Soft,x,H-54,610,26);
        Txt(_root,"本机独立篇章",14,Soft,W-295,H-54,215,26,null,Align.Right);
    }

    private void Borders()
    {
        var world=_play.Capture();
        var split=W*.575f;
        Art(_root,"Elm",0,0,W,H);
        Mat(_root,new Color(Dark,.84f)).Fill();
        Shade(_root,0,0,W,H,new Color(Dark,.15f),new Color(Dark,.85f));
        Txt(_root,"白 榆 冬 赈     /     选择一段国界",17,Gold,51,34,640,35,_ui.Bold);
        Fitted(_root,world.Name,34,Paper,49,78,split-75,56,_ui.Serif,20);
        Fitted(_root,world.Parent!=null?(world.Notes==""?$"延续历史    ·    第 {world.Revision} 次分支":$"延续历史    ·    {world.Notes}"):"先从皇帝书桌上那封去年的信开始。",16,Soft,52,144,split-70,30);
        var area=new Rect2(40,184,split-63,H-340);
        var territory=_root.Put(new BorderArt()).At(area.Position.X,area.Position.Y,area.Size.X,area.Size.Y);
        territory.Setup(_ui, world.Finished.Select(c=>(int)c.Role).ToArray(),r=>{
            var role=(Role)r;
            if(_play.CanStart(role))OpenRole(role);
            else if(_play.IsDone(role))ReadRole(role);
            else Warning("请先完成奥斯温的这一段经历。");
        });
        Txt(_root,$"已点亮   {world.Finished.Length}  /  5    段国界",17,Gold,54,H-142,405,37);
        Txt(_root,"重玩将另存分支。试演的记录与正篇进度分开。",15,Soft,54,H-102,615,33);
        var x=split+3;float w=W-x-45;float step=Math.Min(100,(H-175)/5);
        for(int i=0;i<5;i++)
        {
            var p=_book.Book.People[i];var role=p.Id;
            bool can=_play.CanStart(role),done=_play.IsDone(role);
            var box=Btn(_root,"Role"+i,"",x,74+i*step,w,step-10,
                ()=>{if(done)ReadRole(role);else OpenRole(role);},can&&i==0?Tone.Selected:Tone.Plain,16,"",can||done);
            Txt(box,Numerals[i],22,done?Gold:Dull,11,0,52,step-10,_ui.Roman,Align.Center);
            Txt(box,p.Name,23,done||can?Paper:Dull,74,9,159,35,_ui.Serif);
            Txt(box,p.Position,14,Soft,204,10,w-301,34);
            Txt(box,done?world.Finished.Single(c=>c.Role==role).FinalTitle:p.Motto,15,can||done?Soft:Dull,74,step-56,w-90,36);
            Txt(box,done?"回看":!can?"待开放":_play.MustRevisit(role)?"续办":"进入",15,done?Gold:can?Lichen:Soft,w-101,8,81,35,null,Align.Right);
        }
        Btn(_root,"Back","标题",51,H-61,95,39,Back,Tone.Subtle);
        Btn(_root,"Records","历史节点",157,H-61,117,39,()=>OpenSlots("history"),Tone.Subtle);
        Btn(_root,"Trials","同案对照",284,H-61,121,39,OpenTrials,Tone.Subtle);
        if(_play.IsDone(Role.Ilena))Btn(_root,"AidReview","冬赈复盘",418,H-61,121,39,OpenAidReview,Tone.Subtle);
        if(world.Finished.Length>0)
            Btn(_root,"Fork","从此处另开历史",x,H-84,w*.48f,48,()=>OpenFork(world.Finished[^1].Role),Tone.Plain);
        if(_play.Complete)Btn(_root,"Chorus","五人合卷",x+w*.5f,H-84,w*.5f,48,()=>ShowPage(Place.Chorus),Tone.Primary);
    }

    private void IntroNext()
    {
        if(_screen==Place.Transfer && _page==0){ShowPage(Place.Certificate);return;}
        int length=_screen==Place.Transfer?CourtPages.Length:_screen==Place.Later?_conclusion.Length:_book.Book.Prologue.Length;
        if(_page+1<length){_page++;Refresh();return;}
        if(_screen==Place.Before)OpenRole(Role.Mathilde,true);
        else if(_screen==Place.Later)ShowPage(Place.Borders);
        else OpenAfterTransfer();
    }


}

internal partial class CompassArt : Control
{
    public override void _Draw()
    {
        var p=Size*.5f;
        float r=p.X*.94f;
        DrawArc(p,r*.8f,0,Mathf.Tau,72,Ochre,1,true);
        DrawArc(p,r*.56f,0,Mathf.Tau,72,Gold,1,true);
        for(int i=0;i<8;i++)
        {
            var dir=Vector2.Up.Rotated(i*Mathf.Pi/4);
            var side=dir.Orthogonal()*r*.16f;
            var tip=p+dir*r*(i%2==0?1:.62f);
            DrawColoredPolygon([p,tip,p+side],Gold);
            DrawColoredPolygon([p,tip,p-side],new Color("a87840"));
        }
        DrawCircle(p,r*.125f,Paper);
    }
    private static readonly Color Ochre=new("aa8a50");
}

internal partial class Snow : Control
{
    private double _t;
    public override void _Process(double delta){_t+=delta;QueueRedraw();}
    public override void _Draw()
    {
        var time=(float)_t;
        for(int i=0;i<98;i++)
        {
            float y=(i*211.3f+time*(11+i%16))%Size.Y;
            float x=(i*343.1f+time*7+18*Mathf.Sin((i+time)*.4f))%Size.X;
            DrawCircle(new(x,y),.66f+i%4*.28f,new Color(Paper,.12f+.04f*(i%5)));
        }
    }
}
