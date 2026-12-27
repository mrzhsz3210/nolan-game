using Godot;
using Nolan.Content.Winter;
using Nolan.Core.Winter;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;
using static Nolan.Core.Winter.WinterTime;
using Align=Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    // 试验单只持有可复现的输入和两份只读演练结果。演练不调用 _play 或 _saves。
    private enum SheetPage { Compare, Samples, Edit, Question, Unused }
    private SheetPage _sheetPage;
    private Rehearsal _trialLeft=null!,_trialRight=null!;
    private int _inputPage,_draftSequence,_missingPage;
    private string _editingKey="";
    private void OpenSamples()
    {
        if(_trialLeft==null)
        {
            _trialRight=WinterSession.Rehearse(_book,WinterExamples.All[16]);
            _trialLeft=WinterSession.Rehearse(_book,WinterExamples.All[17]);
        }
        _sheetPage=SheetPage.Compare;
        _dayOfReview=_trialLeft.Sheet.Days.Length-1;
        ShowPage(Place.Samples);
    }
    private void QuitSamples()
    {
        if(_sheetPage==SheetPage.Compare){ShowPage(Place.Trials);return;}
        _sheetPage=_sheetPage is SheetPage.Question or SheetPage.Unused?SheetPage.Edit:SheetPage.Compare;
        Refresh();
    }
    private void SwapSamples()
    {
        (_trialLeft,_trialRight)=(_trialRight,_trialLeft);
        _inputPage=0;
        Refresh();
    }
    private int RowsInTrial=>Math.Clamp((int)((H-277)/58),7,10);
    private int TrialPages=>Math.Max(1,(_trialLeft.Record.Length+RowsInTrial-1)/RowsInTrial);
    private void SampleKey(Key code)
    {
        int delta=code is Key.Right or Key.Pagedown?1:code is Key.Left or Key.Pageup?-1:0;
        if(delta==0)return;
        switch(_sheetPage)
        {
            case SheetPage.Compare:TurnLedger(_dayOfReview+delta);break;
            case SheetPage.Edit:_inputPage=Math.Clamp(_inputPage+delta,0,TrialPages-1);Refresh();break;
            case SheetPage.Question:PageTo(_leaf+delta);break;
            case SheetPage.Unused:_missingPage=Math.Clamp(_missingPage+delta,0,Math.Max(0,(_trialLeft.Unused.Length-1)/8));Refresh();break;
        }
    }
    private void ChangeSample(WinterScript next,bool custom=false)
    {
        if(custom)next=next with{Name=$"手排第 {++_draftSequence} 稿"};
        _trialLeft=WinterSession.Rehearse(_book,next);
        _inputPage=Math.Clamp(_inputPage,0,TrialPages-1);
        _sheetPage=custom?SheetPage.Edit:SheetPage.Compare;
        Refresh();
    }

    private void ReadSamples()
    {
        _ownLedger=_trialLeft.Sheet;_otherLedger=_trialRight.Sheet;
        if(_sheetPage==SheetPage.Compare){ReviewTable(true);return;}
        Art(_root,"Court",0,0,W,H);
        Mat(_root,new Color(Dark,.931f)).Fill();
        if(_sheetPage==SheetPage.Question){TrialPaper();return;}
        bool presets=_sheetPage==SheetPage.Samples,missing=_sheetPage==SheetPage.Unused;
        Txt(_root,presets?"选一份试验单":missing?"未生效的指定":"改一项答复",31,Cream,44,22,251,50,_ui.Serif);
        Fitted(_root,presets?"从相同起点重算左页，右页对照不变。":missing?"条件改变后，该项未出现或所选答复已不可办。":
            $"本卷    /    {_trialLeft.Script.Name}    ·    元旦实领 {_ownLedger.Days[^1].Delivered:#,##0} 户",17,
            Gold,311,25,W-600,43,_ui.Bold);
        Btn(_root,"DoneEditing",missing?"回到改答":"看两本账    ›",W-239,24,195,45,Back,Tone.Primary,17);
        Line(_root,44,91,W-88,Ochre);
        if(presets) ChooseSample();
        else if(missing) ReviewUnused();
        else AlterSample();
    }
    private void SamplesTop()
    {
        Txt(_root,"收讫簿试算",31,Paper,44,19,220,49,_ui.Serif);
        Fitted(_root,"试演组丙    /    固定抽签    ·    原册八百户另计。每格一户，金色为当日新领。试算不存档。",16,Soft,253,26,W-565,40);
        Btn(_root,"CloseSamples","返回同案对照",W-233,23,189,42,Back);
    }
    private void SamplesFoot()
    {
        var a=_trialLeft;var b=_trialRight;
        int changed=a.Record.Count(s=>b.Record.All(o=>s.Scene.Id!=o.Scene.Id || s.Selected.Id!=o.Selected.Id));
        int noLonger=b.Record.Count(s=>a.Record.All(o=>s.Scene.Id!=o.Scene.Id));
        string memo=changed==0 && noLonger==0?"两边答复相同。试试改一项，或换一份试验单。":
            $"本卷新增或改答 {changed} 项，对照另有 {noLonger} 项。";
        if(a.Unused.Length>0)memo+=$"本卷 {a.Unused.Length} 项未生效。";
        Fitted(_root,memo,16,a.Unused.Length>0?Gold:Soft,45,H-83,W-700,56);
        Btn(_root,"SetOther","把本卷留作对照",W-648,H-78,186,51,()=>{_trialRight=_trialLeft;Refresh();},Tone.Plain,16,
            "右页记住这一稿。随后改答、换单都只改动左页。");
        Btn(_root,"ChooseSample","换试验单   /   20 份",W-447,H-78,198,51,()=>{_sheetPage=SheetPage.Samples;Refresh();},Tone.Selected,17);
        Btn(_root,"EditSample","逐项改答    ›",W-234,H-78,190,51,()=>{_sheetPage=SheetPage.Edit;Refresh();},Tone.Primary,18);
    }
    private void ChooseSample()
    {
        float pitch=Math.Min(66,(H-210)/10);
        float w=(W-109)/2;
        var all=WinterExamples.All;
        for(int i=0;i<all.Length;i++)
        {
            int index=i;
            var example=all[i];
            string label=example.Name;
            float x=44+i/10*(w+21),y=115+i%10*pitch;
            var p=Btn(_root,"Sample"+i,"",x,y,w,pitch-6,()=>{
                _inputPage=0;ChangeSample(example);
            },example.Name==_trialLeft.Script.Name?Tone.Selected:Tone.Plain);
            Txt(p,(i+1).ToString("00"),16,Gold,24,0,43,pitch-6,_ui.Bold);
            Txt(p,label,18,Paper,78,0,w-145,pitch-6);
            Txt(p,"›",24,Lichen,w-58,0,34,pitch-6,_ui.Serif,Align.Center);
        }
        Line(_root,44,H-79,W-88);
        Fitted(_root,"从奥斯温到伊蕾娜。未指定的答复取当时第一项可办选择。点「逐项改答」可查原文，安排证词与委托先到。",16,Soft,45,H-66,W-90,43);
    }
    private void AlterSample()
    {
        var a=_trialLeft;var input=a.Script;
        Fitted(_root,"伊蕾娜接手前的次序",17,Paper,44,109,217,44);
        Btn(_root,"FirstWorker",input.WorkersFirst?"卡拉    ·    先办":"卡拉    ·    暂缓",269,110,181,42,
            ()=>ChangeSample(input with{WorkersFirst=!input.WorkersFirst},true),input.WorkersFirst?Tone.Selected:Tone.Plain,16,
            "先办完印务与作证，资料能否转交取决于本人授权。");
        Btn(_root,"FirstClient",input.ClientFirst?"塞莉斯汀    ·    先办":"塞莉斯汀    ·    暂缓",465,110,210,42,
            ()=>ChangeSample(input with{ClientFirst=!input.ClientFirst},true),input.ClientFirst?Tone.Selected:Tone.Plain,16,
            "先接待申请人。咨询、交件和补登依次核对。");
        if(a.Unused.Length>0)
            Btn(_root,"ShowUnused",$"{a.Unused.Length} 项未生效    ›",695,110,181,42,()=>{
                _missingPage=0;_sheetPage=SheetPage.Unused;Refresh();},Tone.Warning,16);
        _inputPage=Math.Clamp(_inputPage,0,TrialPages-1);
        Nav(_root,W-256,112,212,_inputPage,TrialPages,n=>{_inputPage=n;Refresh();},"PickPage");
        var rows=RowsInTrial;
        float row=(H-267)/rows,w=W-88;
        int j=0;
        foreach(var step in a.Record.Skip(_inputPage*rows).Take(rows))
        {
            var op=step.Selected;
            var prior=_trialRight.Record.FirstOrDefault(t=>t.Scene.Id==step.Scene.Id);
            bool changed=prior?.Selected.Id!=op.Id;
            var button=Btn(_root,"Revise_"+step.Scene.Id,"",44,177+j++*row,w,row-6,
                ()=>{_editingKey=step.Scene.Id;_sheetPage=SheetPage.Question;Refresh();},
                changed?Tone.Selected:Tone.Plain,16,prior==null?"对照卷没有这一项。":"对照卷    "+prior.Selected.Label);
            Txt(button,Date(step.When).ToString("MM.dd"),15,Soft,14,0,68,row-6);
            Txt(button,_book.Person(step.Person).Name,16,changed?Cream:Lichen,87,0,102,row-6,_ui.Bold);
            Fitted(button,step.Scene.Title,17,Gold,199,0,226,row-6,_ui.Bold);
            Fitted(button,op.Label,17,Paper,437,0,w-562,row-6);
            Txt(button,prior==null?"新增    ›":changed?"改答    ›":"同答    ›",15,changed?Gold:Soft,w-124,0,98,row-6,null,Align.Right);
        }
        Line(_root,44,H-73,W-88);
        Fitted(_root,"点一行重读当时的事件。改答后从年初重算，未指定或无法照办时取第一项可办答复。悬停看对照卷。",16,Soft,45,H-62,W-90,42);
    }

    private void ReviewUnused()
    {
        var a=_trialLeft;
        int k=0;
        float pitch=Math.Min(68,(H-200)/8);
        foreach(var key in a.Unused.Skip(_missingPage*8).Take(8))
        {
            float y=118+pitch*k++;
            var row=Sheet(_root,Tint,Rule,2).At(44,y,W-88,pitch-6);
            var spec=_book[key];
            string old=spec.Choices.Single(c=>c.Id==a.Script.Picks[spec.Id]).Label;
            var current=a.Record.FirstOrDefault(s=>s.Scene.Id==spec.Id);
            Fitted(row,spec.Title,17,Gold,17,0,234,pitch-6,_ui.Bold);
            Fitted(row,old,16,Paper,269,0,(W-423)*.52f,pitch-6);
            Fitted(row,current==null?"未进入这件事":current.Scene.Choices.Single(c=>c.Id==a.Script.Picks[spec.Id]).Reason,16,
                Lichen,290+(W-423)*.52f,0,(W-423)*.48f,pitch-6);
        }
        Nav(_root,W-271,H-60,227,_missingPage,(a.Unused.Length+7)/8,n=>{_missingPage=n;Refresh();},"Missing");
        Fitted(_root,"暂不执行上述指定。恢复前提后，仍按先前指定的答复重算。",16,Soft,45,H-63,W-389,40);
    }

    private void TrialPaper()
    {
        var step=_trialLeft.Record.Single(s=>s.Scene.Id==_editingKey);
        var e=step.Scene;
        var f=Newspaper("sample/"+e.Id+"/"+_draftSequence,"收讫簿    /    改答试算",
            Stamp(step.When),e.Title,e.Body,e.Picture,"返回清单","PreviousList",e.Choices.Length,
            _book.Person(step.Person).Name+"    /    绿色为这次已选");
        DecisionButtons(f,e,"Replace_",id=>{
            var before=_trialLeft.Script;
            if(id==step.Selected.Id){QuitSamples();return;}
            ChangeSample(before with{Picks=before.Picks.SetItem(e.Id,id)},true);
            int pos=_trialLeft.Record.TakeWhile(s=>s.Scene.Id!=e.Id).Count();
            _inputPage=Math.Clamp(pos/RowsInTrial,0,TrialPages-1);
        },step.Selected.Id);
    }
}
