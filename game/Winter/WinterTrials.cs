using Godot;
using Nolan.Core.Winter;
using Nolan.Core.Winter.Economy;
using Nolan.Core.Winter.Office;
using Nolan.Core.Winter.Politics;
using Nolan.Game.Interface;
using static Nolan.Core.Winter.WinterTime;
using static Nolan.Game.Interface.Ui;
using Align = Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private readonly List<string> _ministry=[], _confidence=[];
    private readonly Dictionary<string,int> _lever=new();
    private readonly Dictionary<string,string[]> _cases=new();
    private void OpenTrials()
    {
        _return=_screen; _trial="supply"; _trialRow=0;
        ShowPage(Place.Trials);
    }
    private void Trials()
    {
        Txt(_root,"同案对照",31,Paper,39,17,240,52,_ui.Serif);
        Btn(_root,"Test_negotiate","危机交涉    ›",208,23,153,41,()=>OpenTalk(),Tone.Selected,16,
            "同案独立试排，含剧透。查看对手、担保、时限和反制。");
        Btn(_root,"Test_news","迟到的消息    ›",376,23,151,41,()=>OpenNews(LaterYears.Trial()),Tone.Plain,16,
            "剧透。对照退位文件生效后各人的消息，以及旧合同的履行。");
        Btn(_root,"Rehearse","收讫簿试算    ›",W-714,23,169,41,OpenSamples,Tone.Primary,16,"比较二十份试验单，改一项答复，再看元旦");
        Btn(_root,"ChapterIndex","按策划章节查    ›",W-528,23,168,41,()=>ShowPage(Place.Catalogue),Tone.Plain);
        Btn(_root,"CaseStudy","铎林听证    ›",W-343,23,175,41,()=>OpenProceedings(true),Tone.Selected);
        Btn(_root,"Back","返回",W-151,23,112,41,Back);
        Line(_root,40,83,W-79,Ochre);
        int i=0;
        (string Key,string Title)[] tabs=[
            ("supply","工钱与家用"),("relief","核查与补发"),
            ("projects","工程与研究院"),("vote","议会试投"),("decade","十年账册"),("season","繁荣与工时"),("mandate","授权与交接"),("ending","建党与取缔"),("chancellor","宰相与副署"),
            ("ministry","施政与人事"),("confidence","倒阁危机"),("transfer","同刻交接"),("economy","经济与工程"),("politics","政治与终局"),("office","行政与监察")];
        foreach(var tab in tabs)
        {
            Btn(_root,"Test_"+tab.Key,tab.Title,41,108+Math.Min(55,(H-204)/tabs.Length)*i++,191,Math.Min(43,(H-205)/tabs.Length-5),()=>{
                _trial=tab.Key;_foldedDraft=false;_notice="";_trialRow=0;_page=0;_trail=0;Refresh();
            },_trial==tab.Key?Tone.Selected:Tone.Plain,H<850?16:17);
        }
        Btn(_root,"ResetTest","恢复初始条件",41,H-82,191,42,ResetLab,Tone.Plain,16);
        var host=Sheet(_root,Deep,Rule,3).At(261,110,W-301,H-149);
        float w=W-301,h=H-149;
        switch(_trial)
        {
            case "projects": Projects(host,w,h);break;
            case "ending": LastParliament(host,w,h);break;
            case "chancellor": Chancellery(host,w,h);break;
            case "ministry": Exercise(host,w,h,_ministry,"Cabinet",WinterOffice.GovernmentCase(_ministry.ToArray()),false,null);break;
            case "confidence": Exercise(host,w,h,_confidence,"Chamber",WinterOffice.Confidence(_confidence.ToArray()),false,null);break;
            case "transfer": TransferComparison(host,w,h);break;
            case "mandate": Decrees(host,w,h);break;
            case "season": Seasons(host,w,h);break;
            case "decade": BalanceSheet(host,w,h);break;
            case "vote": Roll(host,w,h);break;
            case "supply": Supply(host,w,h);break;
            case "relief": ReliefTrial(host,w,h);break;
            default: Gallery(host,w,h);break;
        }
    }
    private void ResetLab(){_foldedDraft=false;_notice="";_quarters.Clear();_badge=false;_projects.Clear();_reform.Clear();_parliament.Clear();_chancellor.Clear();_ministry.Clear();_confidence.Clear();_sealed=false;_handover=null;_trail=0;_lever.Clear();_votes=[12,11,0,1];_casting=null;_trialRow=0;_page=0;Refresh();}
    private int SelectOption(Control host,string key,string label,int index,float x,float y,float w,params string[] names)
    {
        int val=_lever.GetValueOrDefault(key,index);
        Txt(host,label,15,Soft,x,y,121,40);
        float step=(w-120)/names.Length;
        for(int i=0;i<names.Length;i++)
        {
            int n=i;
            Btn(host,"Set_"+key+i,names[i],x+120+i*step,y,step-6,40,()=>{
                _lever[key]=n;Refresh();
            },i==val?Tone.Selected:Tone.Plain,16);
        }
        return val;
    }
    private void StatRow(Control host,float x,float y,float w,params (string Caption,string Value)[] measures)
    {
        int i=0;
        foreach(var t in measures)
        {
            float cell=w/measures.Length;
            var panel=Mat(host,Dark,Rule,2).At(x+i++*cell,y,cell-7,78);
            Txt(panel,t.Caption,14,Soft,15,6,cell-32,26);
            Txt(panel,t.Value,22,Gold,14,32,cell-32,39,_ui.Bold);
        }
    }
    private void Supply(Control host,float w,float h)
    {
        Txt(host,"同一千洛朗订单，谁还能买够东西？",25,Paper,29,16,w-52,45,_ui.Serif);
        float span=Math.Min(w-57,986);
        int roster=SelectOption(host,"roster","排班",1,30,84,span,"百人均分","集中八十人");
        int study=SelectOption(host,"study","研究成果",0,30,135,span,"交叉核册","木作夹具","炉膛余热");
        int coal=SelectOption(host,"coal","冬季煤运",0,30,186,span,"预付进口","改走铁路","等船");
        int credit=SelectOption(host,"credit","商铺赊销",0,30,237,span,"只收现钱","允许赊账");
        var m=WinterMarket.Evaluate(new(Days(1231),"full",new[]{"audit","tools","heat"}[study],true,
            "stagger",roster==0?"share":"focus",credit==1,new[]{"import","rail","wait"}[coal],"old",false));
        Line(host,30,304,w-64,Ochre);
        StatRow(host,30,325,w-52,("总工日",m.Workdays+" 日"),("百户工资",$"{m.Wages:#,##0.##} 洛朗"),
            ("赊购前有缺口",m.ShortHomes+" 户"),("合计缺口",$"{m.Deficit:#,##0.##} 洛朗"));
        Para(host,$"每户食品 {m.Food:0.##} 洛朗，另有房租、取暖等开支。商铺收到现款 {m.Receipts:#,##0.##} 洛朗，增加应收 {m.OnCredit:#,##0.##} 洛朗。"+
            $"还没有填上的家用缺口为 {m.Deficit-m.OnCredit:0.##} 洛朗。",17,Paper,31,423,w-72,84);
        Txt(host,"木作百户与市府的冬赈名单分别取样。试试只改排班，看看平均工钱能解释多少。",15,Lichen,31,h-58,w-62,39);
    }
    private void ReliefTrial(Control host,float w,float h)
    {
        Txt(host,"补到了几户，能据此处理谁？",25,Paper,29,16,w-52,45,_ui.Serif);
        float span=Math.Min(w-57,1006);
        int cause=SelectOption(host,"cause","遗漏起因",2,30,76,span,"门牌变动","积压未办","删去住户");
        int probe=SelectOption(host,"probe","部门承办",0,30,127,span,"入户复核","清查款册");
        int cash=SelectOption(host,"grant","御前签署",0,30,178,span,"十一月十日","十二月十日","没有增拨");
        int answer=SelectOption(host,"response","查后处置",0,30,229,span,"先补发","移送监察","暂缓补正");
        int material=SelectOption(host,"papers","前篇补件",0,30,280,span,"未取得","工日记录","住址补证","两者齐备","改册目击");
        var o=WinterOffice.Evaluate(new(Days(10101),true,true,true,true,cash==2?-1:Days(cash==0?1110:1210),
            Days(1219),new[]{"address","neglect","erase"}[cause],"aid",true,probe==0?"field":"books",
            new[]{"restore","refer","hold"}[answer],(material&2)!=0,material==4 || (material&1)!=0,false,WitnessedDeletion:material==4));
        StatRow(host,30,347,w-52,("原册签收","800 户"),("年底实领",o.Delivered+" 户"),
            (o.TransferDay is {} day?$"市库实收  {Epoch.AddDays(day):M 月 d 日}":"市库未收款",$"{o.Transfer:#,##0.##} 洛朗"),("实际补发",$"{o.Reissued:#,##0.##} 洛朗"));
        Para(host,o.Finding+"。"+o.Evidence+"。",17,Paper,30,442,w-59,72);
        Txt(host,cash==2?"未签准追加，不得以补登代替市库实收。临时食宿另列。":"两次入款都早于十二月十九日到货、二十五日补正。固定交叉核册、及时调卷与先安置。",15,Lichen,30,h-49,w-58,34);
    }

    private void Gallery(Control host,float w,float h)
    {
        if(!_cases.TryGetValue(_trial,out var rows))
            _cases[_trial]=rows=_trial switch
            {
                "economy"=>[..WinterMarket.Comparisons(),..WinterMarket.AdditionalComparisons()],
                "office"=>[..WinterOffice.Comparisons(),..WinterCivilPoll.Comparisons()],
                _=>WinterCabinet.Comparisons()
            };
        float sidebar=Math.Clamp(w*.368f,340,455);
        int n=Math.Clamp((int)((h-105)/47),6,12);
        int pages=(rows.Length+n-1)/n;
        _trialRow=Math.Min(_trialRow,rows.Length-1);
        int index=_trialRow/n;
        int count=0;
        foreach(var line in rows.Skip(index*n).Take(n))
        {
            int k=index*n+count;
            string title=line.Split('\n')[0];
            Btn(host,"Case"+k,title,17,21+count++*47,sidebar-34,41,()=>{
                _trialRow=k;Refresh();
            },k==_trialRow?Tone.Selected:Tone.Plain,15,title);
        }
        if(pages>1)Nav(host,19,h-62,184,index,pages,page=>{_trialRow=page*n;Refresh();},"Cases");
        string[] pair=rows[_trialRow].Split('\n',2);
        Art(host,_trial=="office"?"Court":_trial=="economy"?"Elm":"Chamber",sidebar,1,w-sidebar-1,h*.365f);
        Shade(host,sidebar,0,w-sidebar,h*.365f,new Color(Deep,0),Deep,true);
        float x=sidebar+24,ww=w-x-31;
        Txt(host,$"演练  {_trialRow+1:D2}   /   {rows.Length:D2}",15,Gold,x,h*.365f-47,ww,30,_ui.Bold);
        Txt(host,pair[0],24,Paper,x,h*.365f+9,ww,49,_ui.Serif);
        Para(host,pair[1],18,Paper,x,h*.365f+77,ww,h*.635f-148,null,6);
        if(_trialRow+1<rows.Length)Btn(host,"NextTrial","下一项   ›",w-166,h-62,137,39,()=>{_trialRow++;Refresh();});
    }
}
