using Godot;
using Nolan.Core.Winter;
using Nolan.Game.Interface;
using static Nolan.Core.Winter.WinterTime;
using static Nolan.Game.Interface.Ui;
using Align = Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private Panel? _monthBar;
    private static float Progress(int minute)
    {
        var date=Date(minute);
        return (date.Day-1+(float)(minute%Day)/Day)/DateTime.DaysInMonth(date.Year,date.Month);
    }
    private const float Upper = 105, Lower = 86;
    private static Panel Sheet(Control parent,Color color,Color border=default,int round=0)
    {
        var mat=Mat(parent,color,border,round);
        mat.MouseFilter=MouseFilterEnum.Stop;
        return mat;
    }
    private void OpenSheet(string id,int seen=0)
    {
        _full=_full==id?"":id;
        _sectionIndex=0;_page=0;
        if(_full=="reports")_monthLast=seen;
        Refresh();
    }
    private void OpenPlan(PlayerView v)
    {
        OpenSheet("sheet");
        if(_drawer=="tree" && _play.Planning(v.Role) is {} board)
            _sectionIndex=Math.Max(0,Array.FindIndex(board.Tiles,n=>n.Current));
    }
    private void OpenCity(int city){_city=_city==city?-1:city; _cityFront=true;Refresh();}
    private void Drawer(string id){_drawer=_drawer==id?"":id;_leftPage=0;_cityFront=false;Refresh();}
    private void Desk(PlayerView v)
    {
        var p=_book.Person(v.Role);
        float h=H-Upper-Lower;
        if(v.Week)Neighbourhood(v);
        else
        {
            _atlas=_root.Put(new Atlas{Name="Atlas"}).At(0,Upper,W,h);
            _atlas.Setup(_camera,_ui,v.Cities,_city,OpenCity);
            _root.Put(new CompassArt{MouseFilter=MouseFilterEnum.Ignore}).At(24,Upper+16,63,63);
            Txt(_root,"诺 岚 帝 国",15,Gold,100,Upper+22,205,26,_ui.Serif);
            Txt(_root,"二十城   /   辖区示意",13,Soft,100,Upper+49,180,22);
            float by=H-Lower-53;
            Btn(_root,"ZoomMinus","−",20,by,38,36,()=>_atlas?.ChangeZoom(1/1.19f),Tone.Plain,23);
            Btn(_root,"Center","全图",64,by,60,36,()=>{_camera.Reset();_atlas?.QueueRedraw();},Tone.Plain,15);
            Btn(_root,"ZoomPlus","＋",130,by,38,36,()=>_atlas?.ChangeZoom(1.19f),Tone.Plain,20);
            Btn(_root,"Elm","白榆",W-104,by,82,36,()=>OpenCity(4),_city==4?Tone.Selected:Tone.Plain,16,"查看仓场所在的城市");
            if(_pins.Contains(4) && v.Sections.FirstOrDefault(s=>s.Id=="works") is {} work)
            {
                var pin=Sheet(_root,new Color(Dark,.91f),Ochre,2).At(W/2-218,Upper+10,436,63);
                Txt(pin,"白榆    /    仓场货运",15,Gold,14,5,359,24);
                Txt(pin,work.Lines[2].Text,14,Paper,14,28,384,27);
                Btn(pin,"PinOff","×",391,10,36,40,()=>{_pins.Remove(4);Refresh();},Tone.Subtle,18,"取消固定");
            }
        }

        var strip=Sheet(_root,Dark).At(0,0,W,Upper);
        Btn(strip,"Menu","菜单",17,11,72,38,()=>OpenSlots("manual"),Tone.Plain,16,"存档、读取和返回标题   Esc");
        Txt(strip,p.Name,23,Paper,108,8,138,42,_ui.Serif);
        Btn(strip,"Overview",v.Status+"  ›",220,10,132,39,()=>OpenSheet("overview"),
            _full=="overview"?Tone.Selected:Tone.Plain,15,"查阅当前状态、来源、办理权限和前史");
        var bar=Txt(strip,v.Caption,16,Gold,363,9,W-897,40);
        if(v.Limit is {} limit)
        {
            int stop=v.Caption.LastIndexOf("压力",StringComparison.Ordinal);
            float start=363+_ui.Body.GetStringSize(v.Caption[..Math.Max(stop,0)],Godot.HorizontalAlignment.Left,-1,16).X;
            var track=Mat(strip,Rule).At(start,46,100,5);
            if(v.Stress>0)Mat(track,Lichen).At(0,0,v.Stress,5);
            if(limit.Floor>0)Mat(track,new Color("c6734f")).At(0,0,limit.Floor,5);
            bar.TooltipText=track.TooltipText=limit.Hint+"\n赭色为仍须承担的责任，绿色为可以减轻的部分。";
            bar.MouseFilter=track.MouseFilter=MouseFilterEnum.Stop;
            foreach(var part in track.GetChildren().OfType<Control>())part.MouseFilter=MouseFilterEnum.Ignore;
        }
        Txt(strip,v.Week ? Stamp(v.Minute) : Date(v.Minute).ToString("yyyy 年 M 月"),17,Paper,
            W-536,v.Week?10:5,241,36,_ui.Bold,Align.Right);
        if(v.Week)
        {
            Txt(strip,"本周手记    /    "+Period(v.Minute),17,Lichen,W-277,10,249,40,null,Align.Right);
        }
        else
        {
            _monthBar=Mat(Mat(strip,Rule).At(W-479,45,183,4),Gold).At(0,0,183*Progress(v.Minute),4);
            bool enabled=v.Scene==null;
            Btn(strip,"Pause",v.Playing?"暂停":!enabled?"待答":"继续",W-274,11,78,37,Toggle,v.Playing?Tone.Selected:Tone.Plain,16,
                enabled?"空格切换时间":"须先答复当前事项",enabled);
            int i=0;
            foreach(int n in new[]{1,4,12})
            {
                Btn(strip,"Speed"+n,n+"×",W-189+57*i,11,53,37,()=>Speed(n),v.Speed==n?Tone.Selected:Tone.Plain,16,
                    $"每秒 {n} 日    数字键 {++i}",enabled);
            }
        }
        Line(strip,16,57,W-32);
        float x=18;
        foreach(var s in v.Sections)
        {
            float sw=Math.Max(85,s.Title.Length*18+34);
            Btn(strip,"Tab_"+s.Id,s.Title,x,63,sw,36,()=>{
                if(_full!="")_full="";
                Drawer(s.Id);
            },_drawer==s.Id && _full==""?Tone.Selected:Tone.Subtle,16);
            x+=sw+5;
        }
        if(!v.Week)
        {
            Btn(strip,"AllCities","二十城",x,63,94,36,()=>OpenSheet("cities"),_full=="cities"?Tone.Selected:Tone.Subtle,16);
        }
        if(v.Role==Role.Oswin && v.Minute>=At(1001,10))
            Btn(strip,"TaxTable","税案",x+99,63,81,36,()=>OpenTax(v.Minute>=At(10101)),Tone.Subtle,16);
        if(v.Role==Role.Oswin && v.Reports.Length>0 && v.Sections.Any(t=>t.Id=="money"))
            Btn(strip,"GDP","产出",x+184,63,77,36,OpenSurvey,_full=="survey"?Tone.Selected:Tone.Subtle,16,"查看已送达的二十城统计和历月曲线");
        if(!v.Week)
            Btn(strip,"Opinions","市情",v.Role==Role.Oswin?x+265:x+99,63,82,36,()=>OpenOpinion(_city),
                _full=="opinions"?Tone.Selected:Tone.Subtle,16,"本地思潮、市议会、换届和外埠来信");
        int unread=Math.Max(0,v.Reports.Length-_monthLast);
        Btn(strip,"Reports","报告"+(unread>0?$"  ·  {unread}":""),W-356,63,104,36,()=>OpenSheet("reports",v.Reports.Length),
            _full=="reports"?Tone.Selected:unread>0?Tone.Plain:Tone.Subtle,16,"原报、补报和年度汇总");
        Btn(strip,"Archive","历史档案",W-243,63,112,36,()=>OpenSheet("archive"),_full=="archive"?Tone.Selected:Tone.Subtle);
        Btn(strip,"Preferences","设置",W-119,63,98,36,()=>OpenSheet("options"),_full=="options"?Tone.Selected:Tone.Subtle);
        Line(strip,0,Upper-1,W,Ochre);

        var footer=Sheet(_root,Dark).At(0,H-Lower,W,Lower);
        Line(footer,0,0,W,Ochre);
        string action=v.Week && v.Scene!=null ? Where(v.Scene) : v.Scene!=null ? "待答    /    "+v.Scene.Title : v.Next;
        Txt(footer,action,19,Gold,27,8,W-300,30,_ui.Bold);
        Para(footer,v.Message,16,Soft,27,43,W-291,41,null,1);
        Btn(footer,"Next",v.Scene!=null?v.Week?"进入地点   ›":"回到现场   ›":"下一件事   ›",W-235,15,207,55,Forward,Tone.Primary,20,
            v.Scene!=null?"回到待答事项   Enter":"推进到下一项决定，中途会结算并保留月初存档   Enter");

        if(_drawer!="" && v.Sections.FirstOrDefault(s=>s.Id==_drawer) is {} detail)
            LeftDrawer(v,detail);
        if(_city!=-1 && !v.Week)CityDrawer(v,_city);
        if(_full!="")ReadingRoom(v,false);
        if(_question && v.Scene is {} s1)Decision(v,s1);
        else if(_readingStreet && v.Week)ReadStreet(v);
    }

    private void LeftDrawer(PlayerView v,DetailPage page)
    {
        float w=Math.Clamp(W*.322f,396,518),h=H-Upper-Lower;
        var left=Sheet(_root,new Color(Dark,.98f),Rule,2).At(0,Upper,w,h);
        Txt(left,page.Title,24,Paper,22,10,w-154,40,_ui.Serif);
        Btn(left,"Expand","展开",w-134,10,75,34,()=>OpenPlan(v),Tone.Plain,15);
        Btn(left,"CloseLeft","×",w-53,9,40,36,()=>Drawer(page.Id),Tone.Subtle,21);
        Line(left,20,56,w-38,Ochre);
        bool respond=v.Scene!=null;
        // 摘要随地区、法案版本和屏幕比例变化。按本栏最长一则留出行高，
        // 否则较高的窗口会因多挤进一项，反而截去生效日期后的资格说明。
        float required=88;
        foreach(var entry in page.Lines)
            required=Math.Max(required,38+ParagraphHeight(entry.Text,15,w-53,2));
        var n=Math.Max(1,(int)((h-119)/required));
        int pages=(page.Lines.Length+n-1)/n;
        _leftPage=Math.Clamp(_leftPage,0,Math.Max(0,pages-1));
        float interval=Math.Min(Math.Max(118,required),(h-117)/Math.Max(1,Math.Min(n,page.Lines.Length)));
        int j=0;
        foreach(var row in page.Lines.Skip(_leftPage*n).Take(n))
        {
            float y=63+j++*interval;
            Txt(left,row.Title,17,Gold,25,y,w-113,26,_ui.Bold);
            Txt(left,row.Tag,14,Lichen,w-99,y,78,26,null,Align.Right);
            Para(left,row.Text,15,Soft,25,y+29,w-51,interval-33,null,2);
            Line(left,23,y+interval-5,w-46,new Color(Rule,.7f));
        }
        if(pages>1)Nav(left,14,h-49,161,_leftPage,pages,i=>{_leftPage=i;Refresh();},"Desk");
        Btn(left,"ActionLeft",respond?"办理待答事项":"下一件事",w-193,h-48,171,37,Forward,respond?Tone.Selected:Tone.Plain,16);
    }

    private void CityDrawer(PlayerView v,int id)
    {
        var city=v.Cities[id];
        float w=Math.Clamp(W*.303f,384,486), h=H-Upper-Lower;
        var right=Sheet(_root,new Color(Dark,.98f),Rule,2).At(W-w,Upper,w,h);
        Txt(right,city.Name,24,Paper,21,9,w-192,40,_ui.Serif);
        Btn(right,"CityBoard","市情   ›",w-159,8,94,39,()=>OpenOpinion(id),Tone.Plain,15);
        Btn(right,"CloseRight","×",w-55,7,44,39,()=>OpenCity(id),Tone.Subtle,21);
        Line(right,21,56,w-41,Ochre);
        Txt(right,"辖区人口   /   "+city.Residents.ToString("N0")+" 人",16,Gold,22,68,w-46,30);
        Para(right,city.Industry,16,Paper,22,106,w-46,52);
        Para(right,(city.Treasury!=""?city.Treasury+"\n":"")+city.Comment,15,Soft,22,169,w-42,92);
        if(id==4 && v.Sections.FirstOrDefault(p=>p.Id=="works") is {} works)
        {
            Line(right,21,251,w-41);
            Txt(right,works.Lines[0].Title,20,Gold,22,265,w-157,40,_ui.Serif);
            Btn(right,"Pin",_pins.Contains(4)?"取消固定":"固定运量",w-125,267,105,32,()=>{
                if(!_pins.Remove(4))_pins.Add(4);
                Refresh();
            },_pins.Contains(4)?Tone.Selected:Tone.Plain,15);
            Para(right,works.Lines[0].Text,16,Paper,22,319,w-45,75);
            Para(right,works.Lines[2].Text,15,Soft,22,397,w-45,60);
            Btn(right,"ActionRight",v.Scene?.Id is "yard" or "route"?"办理仓场事项":"查看全国决议",22,h-56,w-44,40,
                ()=>{if(v.Scene?.Id is "yard" or "route")Forward();else if(_drawer!="works")Drawer("works");},Tone.Selected);
        }
        else
        {
            Line(right,21,249,w-41);
            Txt(right,"本篇材料",18,Gold,22,264,w-45,38);
            var record=id!=4?"当前经历尚未取得此地的来信或专门卷宗。":v.Role==Role.Ilena?"已取得的名册、呈报及调卷记录存入政务档案。":"印务和工友的来信分开记录。";
            if(v.Role==Role.Karla)record=_play.LocalOpinion(v.Role)[id].Note;
            Para(right,record,15,Paper,22,307,w-49,130);
            Btn(right,"CityArchive","查看档案",22,h-56,w-44,40,()=>OpenSheet("archive"));
        }
    }

    private void Nav(Control host,float x,float y,float w,int index,int pages,Action<int> set,string prefix="Nav")
    {
        Btn(host,prefix+"Prev","‹",x,y,42,38,()=>set(index-1),Tone.Plain,21,"上一页",index>0);
        Txt(host,$"{index+1} / {pages}",15,Soft,x+42,y,w-84,38,null,Align.Center);
        Btn(host,prefix+"Next","›",x+w-42,y,42,38,()=>set(index+1),Tone.Plain,21,"下一页",index+1<pages);
    }
}
