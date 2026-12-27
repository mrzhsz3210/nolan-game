using Godot;
using Nolan.Core.Winter;
using Nolan.Core.Winter.Economy;
using Nolan.Game.Interface;
using static Nolan.Game.Interface.Ui;
using static Nolan.Core.Winter.WinterTransfer;
using Align = Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private System.Collections.Immutable.ImmutableArray<PastScene> CourtPages =>
        _archiveRole==Role.Ilena?_book.Book.Accession:_book.Book.Interlude;

    private void OpenAfterTransfer()
    {
        if(_archiveRole==Role.Ilena){ShowPage(Place.NewCrown);return;}
        ShowPage(Place.Frozen);
        _sectionIndex=Array.FindIndex(_retirement!.Archive.Tiles,t=>t.Title=="冬季干线");
    }

    private static readonly int[] RelativeTimes=[-1,0,1,14400,72000,73440];
    private static readonly string[] DayTicks=["前一分钟","交接时","后一分钟","十日后","五十日后","验收日"];

    private void TransferComparison(Control host,float w,float h)
    {
        float area=w-47;
        string[] tabs=["交接登记","旧约履行","高压与清醒","最后的局势"];
        float pitch=Math.Min(136,(w-241)/4f);
        Txt(host,"退位书上的时刻",23,Paper,24,12,w-pitch*4-54,43,_ui.Serif);
        int sub=_lever.GetValueOrDefault("handover-sheet");
        for(int i=0;i<tabs.Length;i++)
        {
            int selected=i;
            Btn(host,"HandPage"+i,tabs[i],w-24-(tabs.Length-i)*pitch,13,pitch-5,41,
                ()=>{_lever["handover-sheet"]=selected;Refresh();},sub==i?Tone.Selected:Tone.Plain);
        }
        Line(host,24,70,area,Ochre);
        if(sub==2){PressureTrial(host,area,h);return;}
        if(sub==3){BalanceTrial(host,area,h);return;}
        if(sub==1)
        {
            int moment=SelectOption(host,"ledgerTime","查验日",1,24,92,area,DayTicks);
            int elapsed=RelativeTimes[moment];
            var t=WinterMarket.TransitionWorks(elapsed);
            StatRow(host,24,157,area,("铁路",t.Percent.ToString("0.####")+"%"),("已付 / 合同",$"{t.Paid} / {t.Approved}"),
                ("研究课题",t.ResearchDone?"已结题":t.ResearchPercent.ToString("0.####")+"%"),
                ("路段",t.Open?"已通车":t.Percent==100?"待验收":"施工中"));
            Para(host,t.Summary,18,Paper,24,269,area,111,null,5);
            Line(host,24,398,area,Ochre);
            Para(host,"国玺换了主人，承包人仍派手下的人来问，今天运木枕的车到没到。\n\n铁路依旧约施工，课题结题后施工提速。只读核账，不加拨、改约或任命。",17,Soft,24,421,area,h-432,null,4);
            return;
        }
        int regime=SelectOption(host,"regime","交接前",0,24,86,area,
            "主持敕令","部分限权","先撤令","继位卸相","过渡兼相","继续兼相","先罢免","看守期");
        int cause=SelectOption(host,"deedCause","署名经过",0,24,138,area,"主动亲署","议定后主动","被迫亲署","系统续办");
        Txt(host,"新君依法取得实权",17,Paper,24,190,area*.47f,40,_ui.Bold);
        int late=SelectOption(host,"registry","议会登记",0,24+area*.49f,190,area*.51f,"20:50","21:10");
        long[] moments=[Time(20),Time(20,30),Time(20,31),Time(20,40),Time(20,50),Time(21),Time(21,10)];
        int check=SelectOption(host,"deedTime","核对时刻",5,24,242,area,moments.Select(Clock).ToArray());
        var state=WinterTransfer.Read(new((PreviousPower)regime,(SignaturePath)cause,true,late==1),moments[check]);
        var d=state.Deed;
        static string Mark(long? when)=>when is {} n ? Clock(n) : "未办";
        StatRow(host,24,307,area,("亲署",Mark(d.Signed)),("用玺",Mark(d.Sealed)),("文书与顺位",Mark(d.Checked)),
            ("登记",Mark(d.Registered)),("文书载明","21:00"));
        string tail=state.HandedOver?string.Join("   /   ",state.TrustCaptions):
            state.LockedAfterSignature?"亲署后只可阅读交接演出。":"亲署前仍须由本人决定。";
        string source=state.HandedOver?(state.PersonalRetirement?"亲自办理。":"系统续办，不代领个人记录。"):"";
        Txt(host,state.Ruling,18,Gold,24,389,area,39,_ui.Bold);
        Para(host,state.Consequence+source+"\n"+tail,16,Paper,24,430,area,65,null,3);
        PressureBar(host,state.Burden,24,Math.Min(h-65,500),area);
    }

    private DeedSequence? _sequence;
    private bool DeedInForce => _sequence?.InForce == true;
    private void PrepareAccession()
    {
        _retirement=null;
        _sequence=DeedSequence.Begin(_succession,_archiveRole);
    }
    private void DeedKey(Key key)
    {
        if(_sequence==null || _reload || _zoomPlate!="")return;
        if(_sequence.Stage!="deed" && key is Key.Pageup or Key.Pagedown or Key.Left or Key.Right)
            PageTo(_leaf+(key is Key.Left or Key.Pageup?-1:1));
        else if(_sequence.Stage!="initiative" && key is Key.Enter or Key.KpEnter or Key.Space)
            ContinueDeed("read");
    }

    private void ContinueDeed(string action)
    {
        if(_sequence==null || _screen!=Place.Certificate || _reload || _zoomPlate!="")return;
        var before=_sequence;
        var next=before.Next(action);
        void Save(HearingPath path)
        {
            var pages=_papers.Update(path);
            _saves.StoreProceedings(pages);
            _papers=pages;
        }
        try
        {
            if(before.Stage=="initiative" && _caseThrough)
            {
                var old=PathNow.Entrust(Role.Oswin);
                Save(old with {Campaign=old.Campaign with {Offered=next.Course.Offered}});
            }
            if(next.Stage=="deed" && next.State.HandedOver)
            {
                var projected=_play.Farewell(next.Course.Late,next.Course)
                    ?? throw new InvalidDataException("尚未完成御前篇。");
                bool sovereign=_archiveRole==Role.Oswin;
                if(sovereign && _caseThrough && next.Course.By!=SignaturePath.Delegated &&
                    (!PathNow.Campaign.Retired || PathNow.NeedsOwnSignature))
                    Save(PathNow.Entrust(Role.Oswin).RecordTransfer());
                if(!sovereign && _caseThrough && !PathNow.Campaign.Acceded)
                    Save(PathNow.Entrust(Role.Ilena).RecordAccession());
                _retirement=projected;
            }
        }
        catch(Exception ex) when(BadFile(ex))
        {
            Warning("交接原件未能登记，请重试。"+ex.Message);
            return;
        }
        _sequence=next;
        _succession=next.Course;
        _notice="";
        if(next.Done){ShowPage(Place.Transfer);_page=1;}
        else Refresh();
    }

    private void Certificate()
    {
        if(_sequence==null)PrepareAccession();
        var run=_sequence!;
        if(run.Stage!="deed"){DeedStory(run);return;}
        var record=run.State;
        bool sovereign=_archiveRole==Role.Oswin;
        bool delegated=run.Course.By==SignaturePath.Delegated;
        var sheet=record.Deed;
        Art(_root,sovereign?"Court":"Cabinet",0,0,W,H);
        Shade(_root,0,0,W,H,new Color(Dark,.96f),new Color(Dark,.7f));
        float x=W*.06f,outline=Math.Min(W*.35f,618);
        float width=W-outline-2*x-38;
        Txt(_root,"白 榆 冬 赈    /    兄妹交接推演",17,Gold,x,34,590,41,_ui.Bold);
        if(!run.InForce)Btn(_root,"ExitDeed","退出推演",W-x-158,38,158,46,Back);
        else if(run.CanSkip)Btn(_root,"DeedFast","快进至生效",W-x-158,38,158,46,()=>ContinueDeed("skip"));
        Txt(_root,sovereign?"御前的最后一夜":"请等两只钟都敲完",37,Paper,x,94,W-x-190,68,_ui.Serif);
        string[] items=["奥斯温亲署退位书","加盖国玺","帝国法院核验文书与顺位","中央议会登记","交接生效，伊蕾娜继位"];
        long?[] when=[sheet.Signed,sheet.Sealed,sheet.Checked,sheet.Registered,record.HandedOver?sheet.Effective:null];
        float spacing=Math.Min((H-327)/5,93f);
        float top=178;
        Mat(_root,Ochre).At(x+14,top+spacing*.4f,2,4*spacing);
        for(int j=0;j<5;j++)
        {
            bool past=when[j].HasValue;
            float y=top+j*spacing;
            Mat(_root,past?Lichen:Dark,Gold,12).At(x+3,y+spacing*.4f-11,24,24);
            Txt(_root,items[j],18,past?Paper:Soft,x+48,y,outline-148,spacing*.82f,_ui.Bold);
            Txt(_root,when[j] is long t?Clock(t):"待办",16,past?Lichen:Gold,x+outline-98,y,81,spacing*.82f,null,Align.Right);
        }
        if(sovereign)PressureBar(_root,record.Burden,x,H-128,outline);
        else Fitted(_root,record.LostEarlier?"主持权已撤，继位仍掌实权。":"交接以前，原有职权依旧。",17,Gold,x,H-128,outline,38,_ui.Bold);
        float height=H-top-79;
        var doc=Sheet(_root,Cream,Ochre,3).At(x+outline+38,top,width,height);
        Txt(doc, $"1036 年 12 月 12 日     /     {Clock(record.Minute)}",17,Fern,30,17,width-63,42,_ui.Bold);
        Line(doc,30,70,width-60,Ochre);
        string[] notes=[
            "「都在这里了。您看过以后，请您自己写。」\n书记官摊开一张纸，把墨水瓶推到奥斯温手边。落款底下多出一行空白，特意留给今晚九点。",
            "奥斯温·维萨尔。\n署名完毕，掌玺官压下印章。书记官指着纸上的小字，退位书上连时刻也已写得清清楚楚。",
            "红蜡还热着，书记官吹了两下，立刻抬头，像怕谁看见似的。正本已交给法院来人。",
            "法院核过印鉴，又把继承册翻到有折角的那一页。\n「顺位无误。请把核验书和副本一并送去登记。」",
            run.Course.Late?"议会的书记员又翻了一页。送件人还在路上。":"议会登记簿的一行墨迹很快就干了。\n「现在呢？」\n「还剩十分钟。」",
            run.Course.Late?"钟已经响完。手拿登记簿的书记员依旧站在门口。":"两份文书上的时刻终于成了同一件事。掌玺的官员转身，朝着桌子的另一边走去。",
            "登记簿上添了最后一笔。掌玺官向伊蕾娜弯下腰。"
        ];
        string note=notes[run.Page];
        int font=19;
        while(font>15 && ParagraphHeight(note,font,width-61,4)>height-330)font--;
        Para(doc,note,font,Charcoal,30,85,width-60,height-319,null,4);
        Para(doc,run.Course.Balance?.Terms??"现行法令、核定预算及已签合同仍依原件办理。",16,Olive,30,height-233,width-61,83,null,3);
        Para(doc,record.Ruling,17,Fern,30,height-146,width-60,61,_ui.Bold);
        string label=run.Page switch
        {
            0 when !sovereign=>"听书记官念完",
            0 when delegated=>"看奥斯温亲署并用玺",
            0=>"亲署退位书并用玺",
            1=>"送交帝国法院",
            2=>"等候法院核验",
            3=>"送交议会登记",
            4=>"等到九时",
            _ when !record.HandedOver=>"等待议会登记",
            _=>"读交接尾声"
        };
        Btn(doc,"DeedNext",label,30,height-76,243,50,()=>ContinueDeed("read"),Tone.Selected,18);
        Txt(doc,"第 "+(run.Page+1)+" / "+run.Schedule.Length+" 页",15,Olive,width-193,height-76,155,47,null,Align.Right);
        string mode=(record.Voluntary?"主动退位":"被迫退位")+(delegated?"    /    系统续办，不授本人退位记录。":"    /    退位书由奥斯温亲署。");
        Fitted(_root,mode+(record.HandedOver?record.Consequence:run.InForce?"亲署后仅可继续交接演出。":"署名以后，停止自由办理政务。"),16,Soft,x,H-61,W-2*x,35);
    }

    private void NewCrown()
    {
        var view=_play.NewReign(_retirement!.Succession)!;
        var items=view.Directions;
        Art(_root,"Cabinet",0,0,W,H);
        Shade(_root,0,0,W,H,new Color(Dark,.96f),new Color(Dark,.8f));
        float x=W*.057f;
        Txt(_root,"伊蕾娜·维萨尔    /    新君的任务树    ·    只读",27,Paper,x,32,W-558,59,_ui.Serif);
        Btn(_root,"EarlierTree","回看行政树",W-x-321,39,156,45,()=>ShowPage(Place.Frozen));
        Btn(_root,"ExitTransfer","退出推演",W-x-148,39,148,45,()=>ReadRole(Role.Ilena));
        Line(_root,x,104,W-x*2,Ochre);
        Txt(_root,string.Join("       /       ",view.Trust),17,Lichen,x,118,W-2*x,37,_ui.Bold);
        float area=W-x*2,pitch=(area-64)/items.Length;
        float top=H*.36f,panel=Math.Min(167,H*.19f);
        Txt(_root,"国玺已经移交。旧令各依凭据办理，以下只供查阅。",17,Soft,x,175,area,35);
        Mat(_root,Ochre).At(x+pitch/2,top+panel/2,area-pitch,1);
        for(int k=0;k<items.Length;k++)
        {
            int id=k;
            var button=Btn(_root,"Empress"+k,"",x+k*(pitch+16),top,pitch,panel,
                ()=>{_page=id;Refresh();},_page==k?Tone.Selected:Tone.Plain,15,"查阅交接后的施政方向");
            Txt(button,items[k].Tag,15,Gold,18,panel/2-33,pitch-36,26,_ui.Bold,Align.Center);
            Txt(button,items[k].Title,20,Paper,8,panel/2-7,pitch-16,42,_ui.Serif,Align.Center);
        }
        Line(_root,x,top+panel+55,area,Ochre);
        var topic=items[_page];
        Para(_root,topic.Text,19,Paper,x,top+panel+84,area-240,H-top-panel-118,null,5);
        Btn(_root,"ReadPost","回到尾声",W-x-186,H-142,187,50,Back);
    }
}
