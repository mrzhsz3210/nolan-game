using Godot;
using Nolan.Core.Winter;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;
using static Nolan.Core.Winter.WinterTime;
using static Nolan.Game.Winter.Gazetteer;
using Align = Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private bool _readingStreet;
    private static string StopKey(string? scene)=>scene switch
    {
        "proof" or "return"=>"Elm",
        "directory" or "file" or "alternate" or "noticeMap"=>"Civic",
        "retainer" or "consent" or "directions" or "secondDesk" or "aftercare" or "celestinEnd" or "invitation" or "afternoon"=>"Station",
        "errand" or "shop" or "records" or "treat" or "lunch"=>"Street",
        "freeHour"=>"Houses",
        _=>"Home"
    };
    private StreetCard Street(PlayerView v)=>_book.Book.Wards.First(
        w=>w.Key==(_visit==""?StopKey(v.Scene?.Id):_visit));
    private void ReadStreet(PlayerView v)
    {
        var ward=Street(v);bool visitor=v.Role==Role.Celestin;
        var f=Newspaper("street/"+ward.Key+v.Role,"白榆闲记    /    "+ward.Name+"街区",Stamp(v.Minute),
            visitor?ward.VisitorTitle:ward.ResidentTitle,visitor?ward.Visitor:ward.Resident,ward.Picture,
            "回到街区","HideStreet",1,ward.Places);
        Btn(f.Card,"StreetReturn","沿着原路回去。",33,f.Foot,f.W-66,45,Back,Tone.Selected,18);
    }
    private void Neighbourhood(PlayerView v)
    {
        float h=H-Upper-Lower;
        var stop=v.Scene;
        var here=Street(v);
        bool visitor=v.Role==Role.Celestin;
        string aim=StopKey(stop?.Id);
        Art(_root,_visit!=""?here.Picture:stop?.Picture??v.Artwork,0,Upper,W,h);
        Shade(_root,0,Upper,W*.78f,h,new Color(Dark,.94f),new Color(Dark,0));
        Shade(_root,0,Upper+h*.46f,W,h*.54f,new Color(Dark,0),new Color(Dark,.72f),true);
        float x=W*.042f, area=Math.Min(798,W*.517f);
        float height=Math.Min(367,h-244);
        float y=Upper+Math.Max(21,(h-height-195)/2);
        Txt(_root,"白 榆   /   "+Short(v.Minute)+"   ·   "+Period(v.Minute),28,Paper,x-1,y,area,42,_ui.Serif);
        TimeStrip(_root,v.Minute,x,y+55,area);
        var mat=Sheet(_root,new Color("101d25ee"),Ochre,2).At(x,y+121,area,height);
        var town=mat.Put(new StreetPlan{Selected=here.Key,MouseFilter=MouseFilterEnum.Ignore})
            .At(7,7,area-14,height-14);
        foreach(var district in _book.Book.Wards)
        {
            var pt=StreetPlan.LabelAt(district.Key)*new Vector2(area-14,height-14)+new Vector2(7,7);
            float w=district.Key=="Home"?107:87;
            bool local=district.Key==here.Key,next=district.Key==aim;
            string text=(next?"◆  ":"")+district.Name;
            var key=district.Key;
            Btn(mat,"Place_"+key,text,pt.X-w/2,pt.Y-18,w,36,()=>{
                if(_visit==key && next && stop!=null)Forward();
                else {_visit=key;Refresh();}
            },local?Tone.Selected:next?Tone.Primary:Tone.Plain,15,district.Places+(next?"   ·  本次约定":""));
        }
        Txt(_root,"◆   本次约定      /      可随处看看，读闲记不占时段。",15,Soft,x,y+130+height,area,33);
        float dx=Math.Min(W*.61f,W-474),dw=Math.Min(514,W-dx-x);
        float baseY=y+height+120;
        var detail=Btn(_root,"ReadStreet","",dx,baseY-253,dw,131,()=>{_readingStreet=true;Refresh();},Tone.Plain,16,"读一则街边闲记");
        Txt(detail,"随处看看    /    "+here.Name+"街区",15,Lichen,22,9,dw-47,30);
        Txt(detail,visitor?here.VisitorTitle:here.ResidentTitle,22,Cream,22,43,dw-86,37,_ui.Serif);
        Txt(detail,"›",32,Gold,dw-54,12,34,96,_ui.Roman,Align.Center);
        Txt(detail,here.Places,15,Soft,23,87,dw-69,30);
        if(stop==null)return;
        var button=Btn(_root,"Destination","",dx,baseY-101,dw,101,Forward,Tone.Selected,16,"前往这里，安排本时段的事");
        string hint=stop.Id=="errand"?"只够去一处":stop.Heading.Split('/')[0].Trim();
        Txt(button,"本次约定    /    "+hint,15,Cream,23,11,dw-61,31);
        Txt(button,Where(stop),23,Paper,23,44,dw-70,40,_ui.Serif);
        Txt(button,"›",34,Gold,dw-54,0,34,99,_ui.Roman,Align.Center);
    }
}

// 玩家看到的是可以去的地点和街区登记界线，不在图中标注住户身份或案情。
internal partial class StreetPlan : Control
{
    public string Selected="";
    private static readonly (string Key,string Tint,Vector2 Anchor,Vector2[] Shape)[] Blocks=
    [
        ("Station","534f41",new(.226f,.252f),Points(64,61,345,39,364,74,428,117,304,111,238,130,158,126,65,146)),
        ("Elm","414d45",new(.708f,.193f),Points(345,39,596,20,647,118,560,131,459,128,428,117,364,74)),
        ("Street","61473d",new(.492f,.497f),Points(238,130,304,111,428,117,459,128,472,136,415,190,354,222,277,198,227,159)),
        ("Civic","305351",new(.757f,.54f),Points(472,136,459,128,560,131,647,118,647,181,575,232,491,239,508,272,408,272,354,222,415,190)),
        ("Houses","484c48",new(.252f,.706f),Points(65,146,158,126,238,130,227,159,277,198,354,222,408,272,312,294,178,275,96,227)),
        ("Home","574953",new(.835f,.833f),Points(491,239,575,232,619,230,644,268,645,291,580,302,508,272))
    ];
    internal static Vector2 LabelAt(string id)=>Blocks.First(b=>b.Key==id).Anchor;
    public override void _Draw()
    {
        Vector2 scale=Size/new Vector2(700,319);
        Vector2[] Px(Vector2[] path)=>path.Select(p=>p*scale).ToArray();
        foreach(var b in Blocks)
        {
            var points=Px(b.Shape);
            DrawColoredPolygon(points,new Color(b.Tint).Lightened(b.Key==Selected?.13f:0));
            DrawPolyline([..points,points[0]],new Color("a4997b"),1,true);
        }
        Color road=new Color("decda175");
        void Way(params float[] q)=>DrawPolyline(Px(Points(q)),road,2,true);
        Way(117,76,163,100,206,109,249,120,322,137,361,144,424,146,472,136,550,140,611,130,667,113);
        Way(145,85,169,124,199,182,212,252);
        Way(360,144,410,160,480,195,551,219,611,278);
        Way(360,144,320,164,215,202);
        Way(360,144,366,160,317,206,282,224);
        DrawLine(new Vector2(27,62)*scale,new Vector2(676,12)*scale,new Color("88735d"),4,true);
        DrawDashedLine(new Vector2(27,62)*scale,new Vector2(676,12)*scale,new Color("edd7ac"),1.5f,6,true);
        foreach(var p in Points(119,78,165,98,206,110,279,104,340,131,287,167,329,182,398,165,463,48,471,91,
            548,96,475,151,488,196,540,209,429,234,171,238,611,278))
            DrawRect(new Rect2(p*scale-Vector2.One*2.5f,Vector2.One*5),new Color("e7dcbc"));
        var border=Blocks.First(b=>b.Key==Selected).Shape;
        DrawPolyline(Px([..border,border[0]]),new Color("e1bd78"),2,true);
    }
}
