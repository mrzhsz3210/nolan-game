using Godot;
using Nolan.Core.Winter;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private RoyalPressure? _pressureTrial;

    private void PressureBar(Control host,RoyalPressure state,float x,float y,float w)
    {
        var bound=state.Limit;
        var history=state.History.TakeLast(6).Select(e=>
            $"{e.Text}    {e.Before} → {e.After}    下限 {e.Floor}");
        string hint=bound.Hint+"\n\n近六笔压力记录\n"+string.Join("\n",history);
        string value=state.Retired?"压力已结束":$"压力 {state.Value}    /    下限 {bound.Floor}";
        var label=Txt(host,value,16,Paper,x,y,205,36,_ui.Bold);
        label.TooltipText=hint;
        label.MouseFilter=MouseFilterEnum.Stop;
        var frame=Mat(host,Dark,Rule,2).At(x+209,y+7,w-209,22);
        float span=w-213;
        if(state.Value>0)Mat(frame,Lichen).At(2,2,span*state.Value/100,18);
        if(bound.Floor>0)Mat(frame,new Color("b15c42")).At(2,2,span*bound.Floor/100,18);
        foreach(var node in frame.GetChildren().OfType<Control>())node.MouseFilter=MouseFilterEnum.Ignore;
        frame.MouseFilter=MouseFilterEnum.Stop;
        frame.TooltipText=hint;
    }

    private void PressureTrial(Control host,float w,float h)
    {
        int preset=SelectOption(host,"pressureStart","同日换卷",0,24,83,w,
            "责任 75","责任 56","收回 · 已改革","收回 · 有积案","早期良政","后期收权");
        if(_pressureTrial==null || _lever.GetValueOrDefault("active-pressure",-1)!=preset)
        {
            _pressureTrial=WinterPressure.Study(preset);
            _lever["active-pressure"]=preset;
        }
        var current=_pressureTrial;
        string[] context=[
            "最后的取舍仍在御前。试着歇两晚，或者让同一份责任持续一个月。",
            "同样的 82 点。再歇两晚，或把积案真正交给承办人。",
            "同样收回签批权。高效部门已清掉大半积案。",
            "同样收回签批权。旧案依赖伊蕾娜协调，眼下要亲自理清。",
            "早已办完改革，未曾发生调卷冲突。最后仍有绝对政治优势。",
            "限权后接手积案，争议仍在。最后取得绝对政治优势。"];
        Fitted(host,context[preset],18,Gold,24,133,w,38,_ui.Bold);
        PressureBar(host,current,24,181,w);
        Para(host,current.Limit.Hint,16,Soft,24,226,w,80,null,3);
        StatRow(host,24,307,w,("本次经过",$"{current.Minute/1440} 日"),("高压持续",$"{current.HighDays} 日"),
            ("御前效率",$"{current.Efficiency}%"),("一小时的呈件",$"{current.ReviewMinutes(60)} 分钟"));
        var last=current.History[^1];
        Fitted(host,current.Effect,17,Paper,24,394,w,34);
        string source=current.History.Length==1?"同一份来件":last.Text;
        Fitted(host,$"{source}    {last.Before} → {last.After}     /     受挫 {current.Setbacks} 次。高压不替本人决定政体或退位。",16,Soft,24,432,w,33);
        float pitch=w/5;
        void Use(int number,string id,string caption,Func<RoyalPressure> act,bool enabled=true)
        {
            Btn(host,id,caption,24+pitch*number,h-72,pitch-6,45,()=>{
                _pressureTrial=act();Refresh();
            },Tone.Plain,16,"",enabled);
        }
        string key=current.History.Length.ToString();
        Use(0,"PressureRest","歇一晚    −12",()=>current.AdvanceTo(current.Minute+1440).Rest(key));
        Use(1,"PressureMonth","经过三十日",()=>current.AdvanceTo(current.Minute+30*1440));
        Use(2,"PressureGive","移交积案",()=>current.Delegate(true),current.CanDelegate);
        Use(3,"PressureBlow","呈件受挫",()=>current.Setback(key));
        Use(4,"PressureReset","重读原卷",()=>WinterPressure.Study(preset));
    }

    private void BalanceTrial(Control host,float w,float h)
    {
        int sample=SelectOption(host,"balance","最后的局势",0,24,83,w,
            "占优","失势","接近 · 转好","接近 · 失利","收权占优","平稳交接");
        var facts=WinterPressure.Example(sample);
        string key="offer-"+sample;
        int selection=_lever.GetValueOrDefault(key);
        bool? offered=selection switch {1=>true,2=>false,_=>null};
        var course=WinterTransfer.Original with { Balance=facts, Offered=offered };
        string title=facts.Close?"双方接近，谁先提出退位？":facts.Score>0?"御前仍能继续执政":"皇帝已经失去政治主动权";
        Txt(host,title,22,Gold,24,142,w,39,_ui.Serif);
        Fitted(host,facts.Reasons,16,Paper,24,191,w,41);
        PressureBar(host,WinterPressure.BeforeSignature(course),24,240,w);
        Line(host,24,292,w,Ochre);
        string motion=course.AwaitingOffer?"门外的脚步声停了。尚未等到来人的答复。":
            (facts.Close?offered==true?"奥斯温先开了口。":facts.Next>0?"后来几件召议都办妥了。":"新的反对意见已经送到。":"")+
            (course.Voluntary?"主动退位。":"被迫退位。")+"两种处境都须亲自署名。";
        Para(host,motion,18,Paper,24,313,w,69,_ui.Bold,4);
        Para(host,"交接原件    /    "+facts.Terms+"\n北进艾森马克的争论在交接前发生。军费、工程与国策依旧卷，争论没有开战。",16,Soft,24,390,w,96,null,4);
        void Decide(int id,string name,string title)
        {
            Btn(host,name,title,24+(id-1)*w/3,h-72,w/3-7,45,()=>{_lever[key]=id==3?0:id;Refresh();},
                id==selection?Tone.Selected:Tone.Plain,16,"",id==3||course.AwaitingOffer);
        }
        Decide(1,"PressureOffer","我先提出退位。");
        Decide(2,"PressureWait","听听来人怎样说。");
        Decide(3,"PressureAgain","重读这一局");
    }
}
