using Godot;
using Nolan.Core.Winter;
using Nolan.Core.Winter.Economy;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;
using Align = Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private bool _taxOpen,_assessed;
    private int _townPage;
    private void OpenTax(bool assessed=false)
    {
        _townPage=0;_taxOpen=true;_assessed=assessed;Refresh();
    }
    private void TaxPanel(FiscalSheet s)
    {
        var panel=Sheet(_root,Dark).Fill();
        var doc=s.Data;
        bool prior=s.Unadopted!=null;
        float x=44,w=W-88;
        string title=s.Final?"1029 年二月拟核    /    依据上年决算":"二十城    /    十月试算";
        Txt(panel,title,25,Paper,x,14,w-369,48,_ui.Serif);
        if(!s.CanChange && _play.Active?.Minute>=WinterTime.At(10101) || _screen==Place.Inspect)
            Btn(panel,"SwitchYear",s.Final?"回看十月原案":"对照决算",W-343,18,156,40,()=>{_assessed=!_assessed;Refresh();});
        Btn(panel,"CloseTax","返回    ×",W-168,18,122,40,Back);
        Line(panel,x,76,w,Ochre);
        void Revise(string id,int edit)
        {
            if(_play.Amend(id,edit)){ResumePoint();Refresh();}
        }
        float y=93;
        string[] plans=["old","a","b"];string[] names=["整档","甲案","乙案"];
        for(int k=0;k<3;k++)
        {
            var id=plans[k];
            if(!s.CanChange && id!=s.Plan)continue;
            if(!s.CanChange)Txt(panel,prior?"沿用旧法":names[k]+(s.Plan=="old"?"计征":s.Final?"适用":"原送审稿"),19,Gold,x,y,154,42,_ui.Bold);
            else Btn(panel,"Plan_"+id,names[k],x+k*91,y,82,40,()=>Revise(id,id=="old"?0:s.Changes),
                id==s.Plan?Tone.Selected:Tone.Plain,16);
        }
        if(s.CanChange)
        {
            var levers=new[]{"首界 110 万","第二段 +1 点","分界随物价","只用邮运补"};
            float pitch=(w-306)/4;
            for(int k=0;k<4;k++)
            {
                int flag=1<<k;bool active=(s.Changes&flag)!=0;
                Btn(panel,"Amend"+k,(active?"已选   ":"")+levers[k],x+306+k*pitch,y,pitch-7,40,
                    ()=>Revise(s.Plan,s.Changes^flag),active?Tone.Selected:Tone.Plain,15,"再点一次撤销此项",s.Plan!="old");
            }
        }
        else Txt(panel,s.Status,16,Lichen,x+163,y,w-163,41);
        Txt(panel,s.Terms,15,Lichen,x,142,w,31);
        string[] header=["城市","计缴收入","旧法","甲案","乙案",prior?"原稿试算":"本稿上缴",s.Final?"实际留款":"本稿留款","地方另担","适用额"];
        float maxname=164, col=(w-maxname)/8;
        float line=(H-367)/11;
        static string Figure(decimal m)=>(m/10_000m).ToString("0.####");
        void Row(int index,bool elm,params string[] text)
        {
            float ry=185+index*line;
            if(elm || index%2==0)Mat(panel,elm?Fern:Deep).At(x,ry,w,line);
            Txt(panel,text[0],15,index==0?Gold:Paper,x+13,ry,maxname-12,line,index==0?_ui.Bold:null);
            for(int k=1;k<9;k++) Txt(panel,text[k],15,index==0 || k==5?Gold:k==6?Lichen:Paper,
                x+maxname+(k-1)*col,ry,col-12,line,index==0?_ui.Bold:null,Align.Right);
        }
        Row(0,false,header);
        int i=1;
        foreach(var c in doc.Cities.Skip(10*_townPage).Take(10))
            {
            decimal quoted=s.Unadopted?.Cities.Single(t=>t.Name==c.Name).Proposed??c.Proposed;
            Row(i++,c.Name=="白榆",c.Name,Figure(c.Revenue),Figure(c.Old),Figure(c.A),Figure(c.B),
                Figure(quoted),Figure(c.Keep),Figure(c.Local),s.Final?Figure(c.Applied):"待核");
        }
        Line(panel,x,H-174,w,Ochre);
        string source=prior?$"原稿试算 {Figure(s.Unadopted!.Proposed)} 万    /    旧法适用":s.Final?"适用合计":"本稿合计";
        Txt(panel,$"{source}   {Figure(doc.Proposed)} 万     /     邮运改划   {Figure(doc.Postal)} 万     /     地方另担   {Figure(doc.Local)} 万",
            17,Gold,x,H-165,w-276,34,_ui.Bold);
        Txt(panel,$"民生专账尚缺   {Figure(doc.Gap)} 万     /     中央预计收 {Figure(doc.BudgetIncome)} 万，支 {Figure(doc.BudgetExpense)} 万，缺口 {Figure(doc.BudgetGap)} 万",
            16,Paper,x,H-128,w-192,36);
        Nav(panel,W-243,H-147,188,_townPage,2,z=>{_townPage=z;Refresh();},"Town");
        Txt(panel,prior?"金额为万洛朗。原稿未生效，留款、地方负担和预算均按旧法重算。":"金额为万洛朗。留款尚未扣地方另担。试算不产生实收。",15,Soft,x,H-72,w-409,39);
        if(s.CanChange)
        {
            int serial=_play.Capture().Serial;
            Btn(panel,"ChooseTax",s.Plan=="old"?"保留整档计征":"按此稿准备送审",W-292,H-83,243,50,()=>{
                _taxOpen=false;Pick("tax",s.Plan,serial);
            },Tone.Primary,18);
        }
    }
}
