using Godot;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;
using Align=Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private bool _budgetOpen;
    private void DraftAllowance()
    {
        var forecast=_play.Fiscal()!.Data;
        bool direct=V.Scene!.Choices.Single(c=>c.Id=="divide").Allowed;
        var layer=Sheet(_root,new Color(Dark,.88f)).Fill();
        float w=Math.Min(W-122,1084),h=Math.Min(H-78,646);
        var body=Sheet(layer,Deep,Ochre,2).At((W-w)/2,(H-h)/2,w,h);
        float left=35,area=w-left*2;
        Txt(body,"财 政 部    /    十 月 试 算",15,Lichen,left,17,398,33,_ui.Bold);
        Txt(body,"1029 年度预算分项表",29,Cream,left,55,640,50,_ui.Serif);
        Btn(body,"CloseBudget","回到预算会    ×",w-214,30,177,42,Back,Tone.Plain,16);
        Line(body,left,117,area,Ochre);
        decimal planned=forecast.BudgetExpense+20000m;
        string Money(decimal value)=>(value/10_000m).ToString("#,##0.####");
        StatRow(body,left,136,area,("预计收入 / 万洛朗",Money(forecast.BudgetIncome)),
            ("原列支出 / 万洛朗",Money(forecast.BudgetExpense)),("本笔机动 / 万洛朗","2"),("拟列支出 / 万洛朗",Money(planned)));
        decimal balance=forecast.BudgetIncome-planned;
        Fitted(body,(balance<0?"预计缺口 ":"预计结余 ")+Money(Math.Abs(balance))+
            " 万洛朗。先保留法定支出和已有承诺。机动款只进来年提案，不能补付今冬的旧欠。",16,Soft,left,222,area,37);
        Line(body,left,272,area);
        Txt(body,"社会事务部    /    临时安置",18,Lichen,left,292,430,34,_ui.Bold);
        Txt(body,"邮运    /    转运站修缮",18,Gold,w-468,292,433,34,_ui.Bold,Align.Right);
        int share=direct?_play.Active!.ReliefThousands:10;
        var relief=Txt(body,"",25,Paper,left,334,367,44,_ui.Serif);
        var works=Txt(body,"",25,Paper,w-404,334,369,44,_ui.Serif,Align.Right);
        Txt(body,direct?"合计    20,000 洛朗":"额度    20,000 洛朗",18,Soft,w/2-171,335,342,41,_ui.Bold,Align.Center);
        if(direct)
        {
            var slider=body.Put(new HSlider{Name="AllowanceSlider",MinValue=1,MaxValue=19,Step=1,Value=share,Scrollable=false,
                FocusMode=FocusModeEnum.None,TickCount=19,TicksOnBorders=true,MouseDefaultCursorShape=CursorShape.Hsize})
                .At(left+135,391,area-270,48);
            var baseBar=Box(Ochre,Ochre,2);
            var hot=Box(Fern,Lichen,2);
            foreach(var style in new[]{baseBar,hot}){style.ContentMarginTop=5;style.ContentMarginBottom=5;}
            slider.AddThemeStyleboxOverride("slider",baseBar);
            slider.AddThemeStyleboxOverride("grabber_area",hot);
            slider.AddThemeStyleboxOverride("grabber_area_highlight",hot);
            var less=Btn(body,"LessRelief","−  1,000",left,391,112,47,()=>slider.Value--,Tone.Plain,17,"减安置，加修缮");
            var more=Btn(body,"MoreRelief","+  1,000",w-left-112,391,112,47,()=>slider.Value++,Tone.Plain,17,"加安置，减修缮");
            void Paint(int value)
            {
                less.Disabled=value==1;more.Disabled=value==19;
                relief.Text=$"{value*1000:#,##0} 洛朗";
                works.Text=$"{(20-value)*1000:#,##0} 洛朗";
            }
            Paint(share);
            slider.ValueChanged+=number=>{
                int value=(int)number;
                if(_play.AllocateWinterBudget(value))Paint(value);
            };
            slider.DragEnded+=changed=>{if(changed)ResumePoint();};
            Para(body,"把分界往右拖，临时安置多一千，修缮就少一千。两个部门各要两万。要全给其中一家，可回到预算会选原案。",17,Paper,left,461,area,76,null,5);
            Btn(body,"DivideBudget","按这份分项表送审    ›",w-left-300,h-81,300,49,()=>{
                _budgetOpen=false;
                Pick("budgetPlan","divide",_play.Capture().Serial);
            },Tone.Primary,18);
            Btn(body,"EvenBudget","两边各一万",left,h-81,180,49,()=>slider.Value=10);
        }
        else
        {
            relief.Text="申请 20,000 洛朗";works.Text="申请 20,000 洛朗";
            Line(body,left,400,area);
            Para(body,"宏观调控只定一个大类。请回到预算会，选择优先安排临时安置或修缮转运站。两份申请只能满足一份。",18,Paper,left,432,area,84,null,6);
            Btn(body,"BudgetPriority","决定优先次序    ›",w-left-300,h-81,300,49,Back,Tone.Primary,18);
        }
    }
}
