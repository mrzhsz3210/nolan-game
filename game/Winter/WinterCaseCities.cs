using Godot;
using Nolan.Core.Winter;
using Nolan.Core.Winter.Economy;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;
using Align = Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private WinterCamera _cityCamera=new();
    private static readonly string[] Issues=["查验原件","议会直接取卷","更替皇位","新君实权","追加军费"];
    private static CityView[] CaseCities()=>ElmDeclarations.Read(0).Cities.Select(city=>
        new CityView(city.Name,0,"","","")).ToArray();
    private static ElmStance[] PositionsByCity(ElmDeclaration city)=>
        [city.Inspect,city.Direct,city.Transfer,city.Authority,city.Funds];
    private static Color CityInk(ElmStance answer)=>answer switch {
        ElmStance.Support=>new Color("84d6ad"),
        ElmStance.Oppose=>new Color("fa8766"),
        ElmStance.Conditional=>new Color("efc772"),
        _=>new Color("b1c6d7")
    };
    private void DeclarationButton(bool available)
    {
        Btn(_root,"LocalViews",available?"二十城的回函    ›":"未收地方回函",W-413,H-69,188,45,()=>{
            _caseMap=true;_casePopup=false;_caseAuto=false;
            _cityCamera=new();Refresh();
        },available?Tone.Selected:Tone.Plain,16,
            available?"用地图对照各地的公开答复":"尚未收到可查阅的地方声明。",available);
    }
    private void CitiesAtIssue(HearingPath run)
    {
        var list=run.Declarations(run.IsFamily);
        string date="已公开    /    市议会来文",summary=list.Summary;
        if(run.IsFamily)
        {
            var news=run.LaterBulletin();
            date="另页    /    "+news.Date;
            if(!list.Published)
            {
                Art(_root,"Print",0,0,W,H);
                Shade(_root,0,0,W,H,new Color(Dark,.84f),new Color(Dark,.54f));
                CaseHeading(date,"另页    /    已见报的消息");
                var sheet=Sheet(_root,Deep,Ochre,2).At(41,123,621,372);
                Txt(sheet,"此后收到的剪报",26,Gold,26,19,560,50,_ui.Serif);
                Para(sheet,news.Notice+"\n"+list.Summary,19,Paper,28,98,565,145,null,6);
                Btn(sheet,"ReturnTopic","回到散会当晚",28,289,241,47,Back,Tone.Selected,17);
                return;
            }
            summary=news.Notice+" 本次回看只列地方公函。";
        }
        var city=list.Cities[_caseCity];
        var here=PositionsByCity(city);
        var tones=list.Cities.Select(d=>CityInk(PositionsByCity(d)[_caseIssue])).ToArray();
        float x=36,y=111,h=H-206,rw=Math.Clamp(W*.346f,447,609),w=W-90-rw;
        CaseHeading(date,"铎林调卷    /    二十城声明");
        var map=Sheet(_root,Dark,Rule,2).At(x,y,w,h);
        float pitch=(w-27)/Issues.Length;
        for(int j=0;j<Issues.Length;j++)
        {
            int i=j;
            Btn(map,"Issue"+i,Issues[i],16+i*pitch,12,pitch-5,40,()=>{
                _caseIssue=i;Refresh();
            },i==_caseIssue?Tone.Selected:Tone.Plain,15);
        }
        _atlas=map.Put(new Atlas{Name="CityMap",CityTones=tones}).At(2,65,w-4,h-130);
        _atlas.Setup(_cityCamera,_ui,CaseCities(),_caseCity,i=>{_caseCity=i;Refresh();});
        float box=(w-170)/4;
        int pos=0;
        foreach(var view in new[]{ElmStance.Support,ElmStance.Conditional,ElmStance.Oppose,ElmStance.Wait})
        {
            float u=21+box*pos++;
            Mat(map,CityInk(view)).At(u,h-37,18,5);
            Txt(map,ElmDeclarations.Label(view),15,Paper,u+26,h-53,box-28,36);
        }
        Btn(map,"ResetCity","回到全图",w-143,h-52,122,36,()=>{_cityCamera.Reset();_atlas?.QueueRedraw();},Tone.Subtle,15);
        var memo=Sheet(_root,Deep,Ochre,2).At(x+w+18,y,rw,h);
        Fitted(memo,city.Name,26,Gold,23,15,rw-128,49,_ui.Serif);
        Txt(memo,run.IsFamily?"已刊登":city.Core?"重点城":city.Focus?"另行交涉":"市议会",15,Lichen,rw-134,20,106,39,_ui.Bold,Align.Right);
        Fitted(memo,run.IsFamily?"市议会公开来函    /    不附财政底账":city.Source,14,Soft,24,71,rw-48,29);
        Line(memo,24,111,rw-48);
        Para(memo,city.Text,17,Paper,25,127,rw-50,93,_ui.Serif,5);
        for(int i=0;i<5;i++)
        {
            float top=228+i*34;
            if(i==_caseIssue)Mat(memo,new Color(Dark,.75f)).At(19,top,rw-38,33);
            Txt(memo,Issues[i],16,Paper,32,top,rw-180,32);
            Txt(memo,ElmDeclarations.Label(here[i]),16,CityInk(here[i]),rw-161,top,129,32,_ui.Bold,Align.Right);
        }
        Para(memo,run.IsFamily?"摘录仅列各城同意或保留的事项。原令与具名附件不随来函发表。":city.Reason,15,Soft,26,413,rw-50,h-423,null,3);
        Fitted(_root,summary,16,Lichen,38,H-82,W-610,38,_ui.Bold);
        Txt(_root,"切换上方议题查看各城态度。滚轮缩放，中键拖动，点城市查原函。",14,Soft,38,H-44,W-530,30);
        Nav(_root,W-503,H-72,231,_caseCity,list.Cities.Length,i=>{_caseCity=i;_cityCamera.Reset();Refresh();},"Town");
        Btn(_root,"ReturnTopic","回到本篇    ›",W-245,H-78,210,48,Back,Tone.Primary,17);
    }
}
