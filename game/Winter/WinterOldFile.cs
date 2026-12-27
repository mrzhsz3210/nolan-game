using Godot;
using Nolan.Core.Winter;
using Nolan.Core.Winter.Politics;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;
using Align = Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private string _disclosure="";
    private static readonly string[] ReplyIds=["seal","extract","publish"];
    private static readonly string[] ReplyTitles=["维持封存。退文上写明不准。","准抄发令登记。只交给家属。","核过原令，连署名与玺印一并刊出。"];
    private static readonly string[] ReplyNotes=["家属收到退文，原卷仍封","发令时刻只交给家属，令文仍封","家属与公众可引用原令。行动回报仍封"];
    private void StartOldFile()
    {
        try
        {
            _retirement=null;_sequence=null;_succession=WinterTransfer.Original;_caseAfter="";
            _disclosure=_saves.ReadDecision(_play.Capture().Id);
            ShowPage(Place.OldFile);
        }
        catch(Exception ex)when(BadFile(ex)){Warning("交接推演的回执读不出来，已保留原件。可在别的历史中试演。");}
    }
    private void LegacyContinue()
    {
        if(_screen!=Place.OldFile || _confirm!="")return;
        if(_leaf+1<_leafCount){PageTo(_leaf+1);return;}
        if(_page==7 && _disclosure=="")return;
        if(_page==9){OpenProceedings(false,true);return;}
        _page++;Refresh();
    }
    private void DecideFile(int result)
    {
        if(_page!=7 || _disclosure!="")return;
        string answer=ReplyIds[result],world=_play.Capture().Id;
        Confirm(ReplyNotes[result]+"。兄妹的晚年推演将共用这一答复。另开历史可以重选。现在送出吗？",()=>TryWrite(()=>{
            _saves.FileDecision(world,answer);
            _disclosure=answer;_page=8;
            Refresh();
        }));
    }
    private void OldFileEvent()
    {
        var old=_book.Book.Legacy;
        var index=Array.IndexOf(ReplyIds,_disclosure);
        var phase=_page switch {<=1=>0,2=>1,3=>2,4 or 5=>2,6=>3,7=>4,_=>5};
        var view=WinterCabinet.OldFile(_disclosure,phase);
        var p=old[_page switch {0=>_archiveRole==Role.Oswin?10:11,8=>7+index,9=>12+index,_=>_page-1}];
        string context=_page switch
        {
            0=>_book.Person(_archiveRole).Name+"    /    北行的车次",
            1=>"伊蕾娜    /    旧事",2=>"康拉德·福格特    /    旧事",3=>"奥斯温    /    旧事",
            4=>"马蒂亚斯·温特    /    厂门",5=>"场外    /    另一处火光",6=>"伊蕾娜    /    事后通报",
            7=>"调卷请求    /    御前答复",8=>view.PublicCanCiteOrder?"白榆    /    街头":"白榆    /    家属",_=>"兄妹    /    听证前"
        };
        string label=_page switch
        {
            0=>"晚年交接推演    ·    年份暂用",
            4=>"目击只及厂门，死亡时刻未明",5=>"场外经过    ·    家属尚无行动回报",
            7 when view.Pending=>"本历史的两篇推演共用这份答复",
            7=>"两篇共用    ·    这份答复已经送出",
            8 when view.FamilyCanCiteOrder=>"原令经核公开    ·    未附行动回报",
            8 when view.FamilyCanCiteExtract=>"家属收到摘录    ·    公众只有旧公报",
            8=>"家属收到退文    ·    公众只有旧公报",
            9=>"御前答复已送出，听证另据委任办理",
            _=>"亲历与回忆    ·    不作家属证词"
        };
        Setting(_archiveRole==Role.Ilena?"Cabinet":"Court");
        var f=Newspaper("dossier/"+_archiveRole+"/"+_page+"/"+index,context,p.Date,p.Title,p.Text,p.Picture,
            "退出推演","ExitPast",view.Pending?3:1,label);
        if(view.Pending)
        {
            float pitch=(f.H-f.Foot-30)/3,w=f.W-66;
            for(int i=0;i<3;i++)
            {
                int answer=i;
                var opt=Btn(f.Card,"Release_"+ReplyIds[i],"",33,f.Foot+pitch*i,w,pitch-6,()=>DecideFile(answer));
                Mat(opt,Ochre).At(0,0,4,pitch-6);
                Txt(opt,Numerals[i],18,Gold,11,0,43,pitch-6,_ui.Roman,Align.Center);
                Txt(opt,ReplyTitles[i],18,Paper,63,0,w*.51f-36,pitch-6,_ui.Bold);
                Txt(opt,ReplyNotes[i],16,Soft,w*.51f+30,0,w*.49f-50,pitch-6,null,Align.Right);
            }
            return;
        }
        string action=_page switch
        {
            0=>"她还等过一封电报。",1=>"去御前值房看看。",2=>"下一份，铎林来的。",3=>"那一夜的厂门前",4=>"把目光移到厂区里面。",
            5=>"第一笔救济金拨出以前",6=>"白榆，二十年后",7=>"回看已送出的答复",
            8 when view.FamilyCanCiteOrder=>"向报馆借一份报纸。附上经核原令，再问接令之后的事。",
            8 when view.FamilyCanCiteExtract=>"把登记摘录附在信上。十点半以后呢？",
            8=>"收下退文。请在簿上注明，家属还要再来。",
            _=>"下一份，家属的具名委任。"
        };
        float left=33;
        if(_page>0)
        {
            Btn(f.Card,"PastPrev","回看上页",left,f.Foot,139,45,()=>{_page--;Refresh();});
            left+=151;
        }
        Btn(f.Card,"PastNext",action+"    ›",left,f.Foot,f.W-left-33,45,LegacyContinue,Tone.Selected,18);
        Txt(f.Card,$"铎林旧案    /    {_page+1}    ·    10",14,Olive,33,f.H-34,342,28);
    }
    private string OldEcho()
    {
        if(_caseAfter!="")
        {
            string previous=_disclosure switch {
                "publish"=>"家属手里还有当年那一版印着原令的报纸。",
                "extract"=>"写着十点半的摘录，家属也留着。",_=>"当年的退文，家属一直没有扔。"};
            return previous+_caseAfter;
        }
        var record=WinterCabinet.OldFile(_disclosure,5);
        return record.PublicCanCiteOrder?"这一年，报上已经有人拿那道原令追问特工处的回话了。":
            record.FamilyCanCiteExtract?"钟响到一半，她忽然想起，铎林的家属等了二十年，等到的也是一个时刻。":
            "书桌的另一头还放着封存的案卷。又来了一封信，请求调阅。";
    }
}
