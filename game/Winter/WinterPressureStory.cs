using Godot;
using Nolan.Core.Winter;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;
using Align = Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private void DeedStory(DeedSequence run)
    {
        var story=_book.Book.Proceedings[run.Stage];
        Setting(_archiveRole==Role.Oswin?"Court":"Cabinet");
        bool decide=run.Stage=="initiative";
        var time=run.Stage=="north"?"1036 年    /    交接以前":
            run.InForce?"1036 年 12 月 12 日    "+WinterTransfer.Clock(run.State.Minute):"1036 年 12 月 12 日    /    夜";
        string context=run.Stage switch
        {
            "north"=>run.Ruptured?"北进艾森马克    ·    兄妹已决裂":"北进艾森马克    ·    兄妹的分歧",
            "initiative"=>"此刻尚能主动提出退位",
            "free"=>"主动退位    /    亲署以前",
            "pressed"=>"被迫退位    /    亲署以前",
            "common"=>"两人的政治条件均已落实",
            "ascend"=>"继位生效    /    掌管国玺",
            _=>"已卸任    /    御前旧卷封存"
        };
        string body=story.Text;
        if(run.Stage=="initiative" && run.Course.Balance is {} final)
            body+="\n\n"+final.Reasons;
        if(run.Stage=="north" && _archiveRole==Role.Oswin)
        {
            var pressure=run.State.Burden;
            body+="\n\n"+(pressure.Duties.Absolute?"各处仍等他裁定最后一步。":"桌上的待签件还剩下一叠。")+
                $"过去三十六日，亲裁责任和积案让压力至少保持在 {pressure.Limit.Floor}。";
        }
        var f=Newspaper("deed/"+_archiveRole+"/"+run.Stage,story.Source,time,story.Title,body,story.Picture,
            "退出推演","ExitDeed",decide?2:1,context);
        if(run.InForce)f.Card.GetNodeOrNull<Button>("ExitDeed")?.Hide();
        float width=f.W-66,pitch=(f.H-f.Foot-30)/(decide?2:1);
        if(decide)
        {
            Btn(f.Card,"DeedOffer","由我先说。准备退位书。",33,f.Foot,width,pitch-6,
                ()=>ContinueDeed("offer"),Tone.Selected,18);
            Btn(f.Card,"DeedWait","请门外的人进来，先听听后来的消息。",33,f.Foot+pitch,width,pitch-6,
                ()=>ContinueDeed("wait"),Tone.Plain,18,"仍按后来的政治局势判断，不能保证继续执政。");
            return;
        }
        if(run.Special.Length==0)
        {
            string hint=run.Stage=="north"?"只读争论。没有增支军费、开建工程或改变战争状态。":
                run.Stage=="common"?"同一份交接文书。政治决裂仍然成立，私人关系按原卷。":"交接条件依已经成立的制度和协议生成。";
            Btn(f.Card,"DeedNext",story.Reply,33,f.Foot,width,pitch-6,()=>ContinueDeed("read"),Tone.Selected,18,hint);
            return;
        }
        var option=Btn(f.Card,"DeedNext","",33,f.Foot,width,pitch-6,()=>ContinueDeed("read"));
        var mark=new Color("ffb183");
        Mat(option,mark).At(0,0,5,pitch-6);
        Txt(option,story.Reply,18,Paper,23,0,width*.42f,pitch-6,_ui.Bold);
        var special=Txt(option,run.Special,19,mark,width*.42f,0,width*.58f-22,pitch-6,_ui.Serif,Align.Right);
        special.Visible=false;
        option.MouseEntered+=()=>special.Visible=true;
        option.MouseExited+=()=>special.Visible=false;
        option.AddThemeStyleboxOverride("hover",Box(new Color("502e2b"),new Color("a55940"),1));
    }
}
