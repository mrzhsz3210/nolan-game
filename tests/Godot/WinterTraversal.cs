using Godot;
using Nolan.Game.Winter;

namespace Nolan.Game.Checks;

// 只从呈现的控件读信息，点击与按键通过 Viewport 输入。每次单独建档。
internal sealed class WinterTraversal(Control root, string checkFolder)
{
    private readonly Viewport _viewport = root.GetViewport();
    private readonly bool _capture = OS.GetCmdlineUserArgs().Contains("--screens") && DisplayServer.GetName()!="headless";
    private int _actions;
    private async Task Frames(int count=2)
    {
        for(int i=0;i<count;i++)await root.ToSignal(root.GetTree(),SceneTree.SignalName.ProcessFrame);
    }
    private static void Must(bool condition,string reason)
    {
        if(!condition)throw new InvalidOperationException(reason);
    }
    private T? Maybe<T>(string name) where T:Control =>
        root.FindChildren(name,"",true,false).OfType<T>().SingleOrDefault(x=>x.IsVisibleInTree());
    private T Find<T>(string name) where T:Control => Maybe<T>(name)??
        throw new InvalidOperationException($"找不到 {name} / {Plain()}");
    private IEnumerable<Control> Controls()=>root.FindChildren("*","Control",true,false).Cast<Control>().Where(c=>c.IsVisibleInTree());
    private string Plain()=>string.Join(" | ", Controls().Select(c=>c switch{Label t=>t.Text,Button b=>b.Text,_=>""}).Where(s=>s.Length>0));
    private void Expect(params string[] lines)
    {
        var view=Plain();foreach(var line in lines)Must(view.Contains(line),$"缺文字 {line} / {view}");
    }
    private async Task Click(string name,bool disabled=false)
    {
        var b=Find<Button>(name);
        if(_capture)foreach(var c in Controls())Audit(c,name,c.GetGlobalRect());
        Must(b.Disabled==disabled,"选项状态异常 "+name+" / "+b.TooltipText);
        var pos=b.GetGlobalRect().GetCenter();
        _viewport.PushInput(new InputEventMouseMotion{Position=pos,GlobalPosition=pos},true);
        var hit=_viewport.GuiGetHoveredControl();
        Must(hit==b,$"{name} 在 {pos} 被 {hit?.Name} 遮住");
        foreach(bool down in new[]{true,false})
            _viewport.PushInput(new InputEventMouseButton{ButtonIndex=MouseButton.Left,Position=pos,
                GlobalPosition=pos,Pressed=down,ButtonMask=down?MouseButtonMask.Left:0},true);
        _actions++;
        await Frames();
    }
    private async Task KeyPress(Key key)
    {
        foreach(bool down in new[]{true,false})_viewport.PushInput(new InputEventKey{Keycode=key,Pressed=down},true);
        await Frames();
    }
    private readonly HashSet<string> _overflows=new();
    private void Audit(Control c,string name,Rect2 box)
    {
        if(c is Label label && label.Text.Length>0)
        {
            float width=label.GetThemeFont("font").GetStringSize(label.Text,HorizontalAlignment.Left,-1,label.GetThemeFontSize("font_size")).X;
            if((label.GetLineCount()>label.GetVisibleLineCount() ||
                (label.AutowrapMode==TextServer.AutowrapMode.Off && width>box.Size.X+1))
                && _overflows.Add(label.Text))
                GD.Print($"CHECK_TEXT {name} {box} {label.GetVisibleLineCount()}/{label.GetLineCount()} {width} {label.Text.Replace('\n','/')} ");
        }
        else if(c is Button b && b.Text.Length>0)
        {
            float width=b.GetThemeFont("font").GetStringSize(b.Text,HorizontalAlignment.Left,-1,b.GetThemeFontSize("font_size")).X;
            if(width>box.Size.X-1 && _overflows.Add(b.Text))
                GD.Print($"CHECK_BUTTON {name} {box} {width} {b.Text}");
        }
    }
    private async Task Shot(string name)
    {
        foreach(var c in Controls().Where(n=>n is Label or Button or LineEdit))
        {
            var box=c.GetGlobalRect();
            if(_capture) Audit(c,name,box);
            Must(root.GetGlobalRect().Grow(2).Encloses(box), $"越界 {name} {c.Name} {box} {(c as Label)?.Text}");
        }
        if(!_capture)return;
        await root.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        using var picture=_viewport.GetTexture().GetImage();
        var path=Path.Combine(WinterGame.CheckPath(),$"winter-{root.GetWindow().Size.X}-{name}.png");
        Must(picture.SavePng(path)==Error.Ok,"保存截图失败 "+path);
    }
    private async Task Next(string choice,string? shot=null)
    {
        if(Maybe<Button>("Pick_"+choice)==null)
            await Click(Maybe<Button>("Destination")!=null?"Destination":"Next");
        if(shot!=null)await Shot(shot);
        await Click("Pick_"+choice);
    }
    private async Task Dossier(string answer,bool second=false)
    {
        await Click("LaterCrown");
        Expect(second?"她在下一站下车":"往北去的车");
        foreach(var title in new[]{"请再来一张","陛下，请您停一停","另呈","约在厂门口","二十五分钟","公报用纸","哪一栏留了白"})
        {
            while(Maybe<Button>("LeafNext") is {Disabled:false})await Click("LeafNext");
            await Click("PastNext");Expect(title);
            if(!second && answer=="extract" && title=="陛下，请您停一停")await Shot("dossier");
            if(!second && answer=="extract" && title=="约在厂门口")await Shot("factory");
        }
        if(second)
        {
            Must(Maybe<Button>("Release_publish")==null,"已答复却可再选");
            Expect("这份答复已经送出");await Click("PastNext");
        }
        else
        {
            await KeyPress(Key.Space);await KeyPress(Key.Enter);Expect("哪一栏留了白");
            await Shot("petition");await Click("Release_publish");await KeyPress(Key.Escape);
            Expect("哪一栏留了白");await Click("Release_"+answer);await Click("Confirm");
        }
        Expect(answer switch{"extract"=>"家属收到摘录","publish"=>"原令经核公开",_=>"家属收到退文"});
        await Shot("reply-"+answer);await Click("PastPrev");
        Must(Maybe<Button>("Release_seal")==null,"回看还可重答");await Click("PastNext");
        await Click("PastNext");Expect(answer switch{"extract"=>"借您的表一用","publish"=>"见报的第二天",_=>"一张退文"});
        await Click("PastNext");
        await HearAndSettle(answer,second);
    }

    private async Task Docket(string actions)
    {
        foreach(var id in actions.Split(' ',StringSplitOptions.RemoveEmptyEntries))
        {
            if(Maybe<Button>("Send_"+id)!=null)await Click("Send_"+id);
            await Click("Handle_"+id);
        }
    }
    private async Task HearTo(int steps)
    {
        for(int i=0;i<steps;i++)await Click("HearingStep");
    }

    private async Task HearAndSettle(string answer,bool second)
    {
        Expect("铎林听证");
        if(second){await Click("ContinueHear");await HearTo(1);}
        else
        {
            if(answer=="publish")
            {
                await Click("Profile0_5");await Click("Profile1_1");await Click("Profile2_1");
                await Click("Profile4_1");
            }
            await Click("StartHear");await Click("PrepareHearing");
        }
        Expect("有人吹灭了蜡烛");await HearTo(2);Expect("一支借来的笔");await HearTo(2);
        if(second)
        {
            Must(Maybe<Button>("Submit_house")==null,"重走会场又收了一张纸");
            await HearTo(9);await Click("EndDispute");await Click("Deed");return;
        }
        Expect("写在下面");
        await Click(answer=="extract"?"Submit_court":"Submit_house");
        await HearTo(8);
        if(answer=="publish")
        {
            Expect("一个很小的字");
            await Shot("imperial-reply");await Docket("seal sign first");
            await Click("HideCrisis");await Click("Record1");Expect("封存令签收");
            await Click("OpenRecord");await Docket("second");
            Expect("两令都到了");await Click("Record2");Expect("冻结");await Shot("orders");
            await Click("TalkOnFile");Expect("两令之后");await Shot("linked");await Click("NSave");await Click("NDay");
            await Click("NLoad");await Click("NBack");Expect("两令都到了");
            await Click("CityOpinion");Expect("二十城争夺","政治交涉");await Shot("contest");
            if(_capture)Must(Find<Atlas>("ContestMap").CanPickLabels(),"争夺地图文字遮挡");
            await Click("District_envoy");Expect("还有谁来");await Shot("visitor");await Click("MailNext");
            await Click("District_envoy",true);await Click("District_draw",true);
            await Click("VillageList");await Click("DistrictRow4");await Click("District_envoy",true);
            await Click("DistrictRow8");await Click("DistrictTab1");await Click("District_pledge");await Shot("promise");
            if(Maybe<Button>("Dismiss")!=null)await Click("Dismiss");
            await Click("District_keep");if(Maybe<Button>("Dismiss")!=null)await Click("Dismiss");
            await Click("DistrictRow4");await Click("DistrictTab1");await Click("District_ask");
            if(Maybe<Button>("MailNext")!=null)await Click("MailNext");
            if(Maybe<Button>("Dismiss")!=null)await Click("Dismiss");
            await Click("DistrictTab2");await Shot("telegram");await Click("VillageMap");
            await Click("CabinetAgain");await Docket("cabinet contest guard finish reserve keep finish");
            Expect("各城分别答复");
            await Click("LocalViews");await Shot("city-table");
            if(_capture)Must(Find<Atlas>("CityMap").CanPickLabels(),"二十城地图点位或地名缺失、遮挡");
            await Click("Issue2");await Click("Issue4");
            for(int i=0;i<15;i++)await Click("TownNext");
            await Click("Issue1");await Click("ResetCity");await Shot("city-reply");await Click("ReturnTopic");
            await Docket("consult pledge deliver");await Click("LocalViews");await Click("Issue2");
            for(int i=0;i<15;i++)await Click("TownPrev");
            Expect("已收到隐去姓名");await Shot("cities");
            await Click("ReturnTopic");await Docket("finish stand");await Shot("petition-again");
            await Docket("consent finish remove");
            Expect("待签的条件");await Click("TermsLetter");Expect("回程三枚");await Click("MailNext");
            await Click("Bid_terms");Expect("核账制度保留");await Shot("post-office");
            await Click("ReadSettlement");Expect("退回补正");await Click("MailNext");await Click("AfterAgreement");
            await Docket("statute transfer investigate");
            await Click("HideCrisis");Expect("已刊原令");await Click("Record1");await Click("CabinetBookNext");await Shot("paper-log");
            await Click("OpenRecord");await Docket("publish propose vote budget claim");
        }
        else if(answer=="extract")
        {
            Expect("退回来的东西");
            Must(Maybe<Button>("Handle_seal")==null,"法院案出现御前封存选项");
            await Docket("file transfer investigate publish propose vote budget");
            await Shot("family-cash");await Docket("claim");
        }
        else await Docket("permit transfer investigate limit propose vote defer");
        await Click("EndDispute");Expect(answer=="seal"?"拨款待议":"2000");
        await Click("Record3");await Shot("case-out"+answer);
        if(answer=="publish")
        {
            await Click("AgainCity");await Click("Confirm");Expect("公主殿下的车次");
            await Click("MailNext");await Click("NextVisitDay");await Click("PauseOpinion");Expect("正在重走二十城");
            await Click("ContinueHear");await Click("District_local");Expect("明春再来");
            await Click("MailNext");await Shot("elm-again");await Click("DistrictTab1");await Click("District_pledge");
            if(Maybe<Button>("Dismiss")!=null)await Click("Dismiss");
            await Click("ToWithdrawal");Expect("会失约");await Click("Return");
            await Click("NextVisitWeek");await Click("District_keep");
            if(Maybe<Button>("Dismiss")!=null)await Click("Dismiss");
            await Click("ToWithdrawal");await Click("CloseWindow");Expect("请添一栏");await Click("MailNext");
            await Click("Bid_refuse");Expect("原卷已经签过字");await Shot("refuse");await Click("Bid_branch");
            Expect("另开一卷");await Click("ReadSettlement");Expect("两封回信");await Click("MailNext");
            await Click("AfterAgreement");await Click("CabinetShelf");await Click("SelectRollPrev");
            await Click("LookAs0");await Click("ContinueHear");await Click("EndDispute");
            GD.Print("PASS winter rival and oath");
        }
        await Click("Deed");
    }

    private async Task Receipts()
    {
        async Task Entry(string key)
        {
            while(Maybe<Button>("PickPagePrev") is {Disabled:false})await Click("PickPagePrev");
            for(int page=0;page<12 && Maybe<Button>("Revise_"+key)==null;page++)
                await Click("PickPageNext");
            await Click("Revise_"+key);
        }
        await Click("Rehearse");Expect("实领 999 户","实领 1,000 户","少发 1 户");
        await Shot("samples");await Click("Morning");Expect("找不开");
        await Click("OtherMorning");Expect("敲重一点");await KeyPress(Key.Escape);
        await Click("SetOther");Expect("实领户数相同");
        await Click("EditSample");await Entry("travel");Expect("桌上两张价目");
        await Shot("redo");await Click("Replace_loan");Expect("元旦实领 1,000 户");
        await Click("DoneEditing");Expect("多发 1 户");await Click("SwapTrial");Expect("少发 1 户");
        await Click("AidDay25");await KeyPress(Key.Right);Expect("12 月 27 日");await Click("AidDay31");
        int[] expected=[1000,982,1000,1000,1000,1000,800,944,980,872,1000,1000,1000,800,800,1000,1000,999,1000,982];
        for(int i=0;i<expected.Length;i++)
        {
            await Click("ChooseSample");
            if(i==0)await Shot("samples-list");
            await Click("Sample"+i);Expect(Nolan.Content.Winter.WinterExamples.All[i].Name,$"实领 {expected[i]:#,##0} 户");
        }
        await Click("ChooseSample");await Click("Sample1");await Click("EditSample");await Click("FirstWorker");
        Expect("元旦实领 1,000 户");
        await Entry("release");Expect("请念给我听");await Click("Replace_quiet");Expect("元旦实领 982 户");
        await Click("FirstClient");Expect("元旦实领 1,000 户");await Shot("amend");
        await Click("DoneEditing");await Click("Morning");Expect("写给自己的信");await Click("Fold");
        await Click("ChooseSample");await Click("Sample13");await Click("EditSample");await Entry("vote");
        await Click("Replace_no");Expect("2 项未生效");await Click("ShowUnused");Expect("落款的地方","纸角上的旧折痕");
        await Shot("blocked");await KeyPress(Key.Escape);await Click("DoneEditing");
        await Click("CloseSamples");Expect("同案对照");GD.Print("PASS winter 20 live ledgers");
    }
    private async Task NegotiationRoom()
    {
        async Task Choose(string id)
        {
            string name="N_"+id;
            for(int i=0;i<5 && Maybe<Button>(name)==null && Maybe<Button>("NMore") is {Disabled:false};i++)
                await Click("NMore");
            await Click(name);
        }
        async Task Start(string id)
        {
            await Click("NRestart");await Click("NCase_"+id);Expect("两令之后");
        }
        await Click("Test_negotiate");Expect("保管提议尚未送出");await Shot("talk");
        await Choose("offer");await Click("NNext");Expect("请别把两页钉在一起");await Shot("josef");
        await Click("NSave");await Choose("study");await Click("NLoad");
        Expect("请别把两页钉在一起","本人答复之前");await Choose("reserve");await Click("NNext");
        Expect("接受担保");await Choose("promise");await Choose("authorize");Expect("档案官尚未交件");await Shot("waiting");
        await Choose("deliver");Expect("已收原件");await Click("NNext");await Click("NTab4");
        await Choose("settle");await Click("NNext");Expect("风从门下进来");await Choose("meet");await Click("NNext");
        await Click("NPreview");Expect("依本次交涉试写");await Click("NewsSiblings");Expect("维萨尔家");
        await Click("ReadNews");await Click("LeavePost");Expect("交涉结卷");await KeyPress(Key.F9);
        await Choose("reserve");await Click("NNext");await Choose("promise");await Click("NNext");Expect("交卷失约");
        await Click("NRestart");await Shot("situations");await Click("NBack");
        foreach(var sample in Nolan.Core.Winter.WinterNegotiation.Cases)
        {
            await Start(sample.Id);
            for(int i=0;i<5;i++)
            {
                await Click("NTab"+i);
                if(Maybe<Button>("NMore") is {Disabled:false})await Click("NMore");
            }
            if(Maybe<Button>("NView") is {Disabled:false})
            {
                await Click("NView");
                for(int i=0;i<5;i++)await Click("NTab"+i);
            }
        }
        await Start("balance");await Choose("offer");await Click("NTab1");await Choose("fund");await Click("NView");
        await Choose("dispatch");await Choose("ledger");await Choose("wagons");await Shot("joint");await Click("NDay");
        await Click("NNext");await Choose("study");await Click("NTab0");await Choose("oppose");await Click("NNext");
        await Shot("opposed");await Click("NTab1");await Shot("joint-paid");
        await Start("withdraw");await Shot("recall");await Click("NNext");Expect("那个「代」字");await Choose("sign");
        await Click("NNext");await Choose("reserve");await Shot("lost-power");
        await Start("confirm");await Choose("recall");await Click("NNext");await Choose("study");
        await Click("NNext");await Click("NNext");Expect("废纸背面");await Choose("sign");
        await Choose("canvass");await Choose("vote");await Choose("order");await Click("NNext");await Shot("replaced");
        await Click("NBack");Expect("同案对照");
        GD.Print("PASS winter negotiation 13 starting conditions and personal answers");
    }

    private async Task IndexAndExercises()
    {
        await Click("ChapterIndex");
        for(int i=0;i<Nolan.Content.Winter.WinterCatalogue.All.Length;i++)
        {
            if(i%8==0)await Click("IndexPart"+(i/8));
            await Click("IndexItem"+i);
            Expect(Nolan.Content.Winter.WinterCatalogue.All[i].Task);
        }
        await Shot("index");await KeyPress(Key.Left);await KeyPress(Key.Down);
        await Click("IndexPart1");await Click("IndexItem9");await Click("JumpIndex");Expect("第二十二席手里的一票");
        await Click("ChapterIndex");await Click("IndexPart2");await Click("IndexItem21");
        await KeyPress(Key.Enter);Expect("家用");
        await Click("ChapterIndex");await Click("IndexPart5");await Click("IndexItem46");await Click("JumpIndex");
        Expect("铎林听证");await Click("LeaveDesk");
        GD.Print("PASS winter chapter index");
    }

    private async Task FiveWitnesses()
    {
        await Click("CaseStudy");await Shot("case");await Click("LookAs3");await Click("Profile0_2");
        await Click("Profile5_1");await Click("StartHear");await Shot("agency");
        await Click("RiskNotice");await Click("ReleaseNotice");await Click("PrepareHearing");
        await Click("HideHearing");await Click("NoLobby",true);await Click("CaseSpeed12",true);
        await Click("CaseSpeed4");await Click("HearSeat21");await Shot("first-meeting");
        await Click("ReopenPaper");await HearTo(2);Expect("那间屋子里");
        await Click("HideHearing");await Click("CaseSpeed12");await Click("PlayClock");
        await Frames(10);Expect("交给谁");await HearTo(1);Expect("写在下面");
        await KeyPress(Key.Space);await KeyPress(Key.Enter);
        var option=Find<Button>("Submit_house");
        var pos=option.GetGlobalRect().GetCenter();
        _viewport.PushInput(new InputEventMouseMotion{Position=pos,GlobalPosition=pos},true);
        await Frames();Expect("温特先生，请您想想。");
        Must(!Plain().Contains("平票") && !Plain().Contains("援例"),"预先读到旧例");
        await Shot("write");await KeyPress(Key.F5);await Click("Dismiss");await Click("Submit_court");
        await KeyPress(Key.F9);await Click("Confirm");Expect("写在下面");
        await Click("HideHearing");await Click("HearingNext",true);await Click("PlayClock",true);
        await Click("ReopenPaper");await Click("Submit_house");await KeyPress(Key.F5);await Click("Dismiss");
        await HearTo(1);await KeyPress(Key.F9);await Click("Confirm");Expect("一张还没干的纸");
        await HearTo(1);await Click("HideHearing");Expect("法院 22","议会 22","弃权 1");await Click("HearSeat34");
        await Shot("vote");await Click("ReopenPaper");await HearTo(5);await Click("HideHearing");Expect("议会 23");
        await Click("ReopenPaper");await HearTo(2);Expect("他坐在对面");
        await Click("ReturnLetter");Expect("信纸背面");await Click("LaterNews");Expect("尚未收到");
        await Click("ReturnTopic");await Click("HomeAfter");
        foreach(int person in new[]{2,4,1})
        {
            await Click("LookAs"+person);await Click("ContinueHear");await HearTo(5);
            Must(Maybe<Button>("Submit_court")==null,"他人再次作答");
            await HearTo(9);
            if(person!=1)
            {
                Expect(person==2?"一份晚报的价钱":"一根烛芯");
                Must(Maybe<Button>("Exchange")==null,"家属打开御前命令");
                await Click("HomeReply");await Click("HomeAfter");continue;
            }
            await Docket("direct transfer investigate publish propose vote budget wait");
            await Click("EndDispute");Expect("尚未签领");await Click("Deed");
        }
        await Click("LookAs3");await Click("ContinueHear");await HearTo(5);
        await Click("Submit_court");await KeyPress(Key.Escape);Expect("写在下面");
        await Click("Submit_court");await Click("Confirm");await HearTo(8);
        await Click("ReturnVisit");Expect("头一个去");await Click("HomeAfter");
        await Click("SelectRollPrev");await Shot("case-shelf");await Click("SelectRollNext");
        await Click("LookAs0");await Click("ContinueHear");await HearTo(14);Expect("退回来的东西");
        await Click("HideCrisis");await Click("CabinetShelf");await Click("LeaveDesk");
        GD.Print("PASS winter hearing and cabinet");
    }
    private async Task Alternate()
    {
        async Task Read(string choices)
        {
            foreach(var next in choices.Split(' '))
            {
                if(Maybe<Button>("Pick_"+next)==null)
                    await Click(Maybe<Button>("Destination")!=null?"Destination":"Next");
                int guard=0;
                while(Maybe<Button>("LeafNext") is {Disabled:false})
                {
                    Must(guard++<10,"事件翻页没有结束");
                    await Click("LeafNext");
                }
                await Click("Pick_"+next);
            }
        }
        await Click("NewHistory");await Click("Confirm");await Click("Role0");
        await Read("begin works auto watch old audit deputy reroute wait");
        await Click("HideQuestion");await Click("Tab_tree");await Click("Expand");
        Expect("冻结","煤荒应急","临时槽","原两槽");string Node(string title)=>Controls().OfType<Button>().Single(btn=>btn.Name.ToString().StartsWith("Node",StringComparison.Ordinal)
            && btn.GetChildren().OfType<Label>().Any(t=>t.Text==title)).Name.ToString();
        await Click(Node("冬运接济"));Expect("30 / 56 日");
        await Click(Node("来岁仓储"));Expect("15 / 70 日");await Shot("freeze");await Click("CloseSheet");await Click("CloseLeft");
        await Read("heat a solo read share no budget favor no ask file yes sign finish");
        await Click("ToBorder");await Click("Role0");await Dossier("seal");await KeyPress(Key.Escape);await Click("ReadTax");
        Expect("旧法适用","719.15","原稿试算");await Shot("declined-tax");
        await Click("SwitchYear");Expect("甲案原送审稿");await Click("CloseTax");await Click("Back");
        await Click("Role1");await Read("collect open ready send");
        await Click("Pick_rush",true);await Read("skip ledger no books read split refer record finish");
        await Click("AidReview");await Click("Payee");await Click("Exhibit3");
        foreach(var move in "receipt start finish trace".Split(' '))await Click("Inquiry_"+move);
        Expect("相互印证");await Click("Inquiry_refer");
        Expect("劳驾，替我拿一下");await Shot("gloves");await Click("FileAudit");await Click("NewInquiry");
        foreach(var move in "receipt start finish trace withdraw".Split(' '))await Click("Inquiry_"+move);
        Expect("调阅权已停");await Click("Inquiry_close");Expect("借条");await Click("FileAudit");await Click("NewInquiry");
        await Click("Inquiry_receipt");await Click("Inquiry_withdraw");Expect("调阅权已停");
        await Click("Inquiry_close");Expect("借条");await Click("FileAudit");await Click("BackToAccounts");await Click("Back");
        await Click("ToBorder");await Click("Role2");await Read("mill wage circle meeting");await Click("Pick_sign",true);
        await Read("quiet bread finish");
        await Click("ToBorder");await Click("Role3");await Read("desk oral forms explain help limit out read post wall study finish");
        await Click("ToBorder");await Click("Role4");await Click("SkipIntro");await Read("curtain tailor skirt yes");
        await Click("Pick_walk",true);
        await Read("practice home alone letter first laugh teach marks listen finish");
        await Click("ToBorder");await Click("ToBorder");await Click("Back");
        GD.Print("PASS winter alternate route");
    }
    private void VerifyPaintings()
    {
        var book=Nolan.Content.Winter.WinterLibrary.Load().Book;
        var names=book.People.Select(s=>s.Painting)
            .Concat(book.Scenes.Select(s=>s.Painting)).Concat(book.Wards.Select(s=>s.Picture))
            .Concat(book.StreetEndings.Values.Select(s=>s.Picture))
            .Concat(book.Proceedings.Values.Select(s=>s.Picture))
            .Concat(new[]{book.Prologue,book.Afterword,book.Legacy,book.Interlude,book.Amendment,book.Accession}
                .SelectMany(list=>list.Select(s=>s.Picture))).Distinct().ToArray();
        foreach(var name in names)
        {
            string path=$"res://Winter/Art/{name}.png";
            Must(ResourceLoader.Exists(path) && (!_capture ||
                GD.Load<Texture2D>(path) is {} t && t.GetWidth()>500 && t.GetHeight()>500),"试演插图未完整打入包内 "+path);
        }
        GD.Print($"PASS winter artwork {names.Length}");
    }
    public async void Run()
    {
        try
        {
            await Frames(4);
            if(_viewport.GuiGetHoveredControl()==null)_viewport.NotifyMouseEntered();
            GD.Print($"Winter UI  {root.Size} / {root.GetWindow().Size} / {DisplayServer.GetName()}");
            VerifyPaintings();
            await Shot("title");
            if(_capture && (OS.GetCmdlineUserArgs().Contains("--proof-only") || OS.GetCmdlineUserArgs().Contains("--proof")))
            {
                await ((WinterGame)root).CheckPrintedPages((c,name)=>Audit(c,name,c.GetGlobalRect()));
                Must(_overflows.Count==0,$"校样有 {_overflows.Count} 处超界");
                if(OS.GetCmdlineUserArgs().Contains("--proof-only")){root.GetTree().Quit();return;}
                await Frames();
            }
            if(OS.GetCmdlineUserArgs().Contains("--talk-only"))
            {
                await Click("Trials");await NegotiationRoom();
                await Click("ChapterIndex");await Click("IndexPart6");await Click("IndexItem49");await Click("JumpIndex");
                await Click("NBack");await Click("IndexItem50");await Click("JumpIndex");await Click("LeavePost");
                await Click("ReturnIndex");await Click("Back");await Shot("title-return");
                Must(_overflows.Count==0,"危机页有排版超界");
                root.GetTree().Quit();return;
            }
            if(OS.GetCmdlineUserArgs().Contains("--ledger-only"))
            {
                await Click("Trials");await Receipts();await Click("Back");await Shot("title-return");
                Must(Maybe<Button>("NewHistory")==null,"试算泄露个人进度");
                Must(_overflows.Count==0,"收讫簿超界");
                root.GetTree().Quit();return;
            }
            await Click("Guide");Expect("从去年的一封信开始");await Shot("guide");
            await Click("GuideNext");Expect("换一双眼睛");await Click("GuidePrev");await KeyPress(Key.Right);
            await Click("GuideNext");Expect("让两份历史并排放着");await Click("GuideNext");
            Expect("试着只改一件事");await Click("GuideNext");Expect("走到后来那一年");await Click("GuideNext");Expect("先等哪封回信");
            await Click("GuideNext");Expect("晚到的三封消息");await Click("GuideNext");
            await KeyPress(Key.F1);await Click("CloseGuide");
            await Click("Start");
            await Shot("borders");
            await Click("Role1",true);
            await Click("Role0");
            await Shot("map");
            await Click("Overview");Expect("国家概览","政务压力","尚未生效");await Shot("states");
            await Click("Jump_tree");await Click("CloseSheet");await Click("CloseLeft");
            await Click("ZoomPlus");
            await Click("Tab_tree");await Click("Expand");await Click("Node4");await Shot("focus");
            await Click("Brief");Expect("卷边札记","玩具");await Shot("brief");await Click("CloseBrief");
            await Click("CloseSheet");
            await Click("CloseLeft");await Click("Center");
            await Click("Preferences");await Click("Edges");await Shot("settings");await Click("CloseSheet");
            await Click("Next");
            Expect("去年留下的一封信");
            await KeyPress(Key.Space);await KeyPress(Key.Enter);
            await Shot("letter");
            await Click("ExpandPlate");await KeyPress(Key.Space);await Click("ClosePlate");Expect("去年留下的一封信");
            if(Maybe<Button>("LeafNext") is { Disabled:false })
            {
                await Click("LeafNext");await Shot("next-leaf");await KeyPress(Key.Left);
                Must(Find<Button>("LeafPrev").Disabled,"开场信件没有返回第一页");
            }
            await Click("HideQuestion");await Click("Overview");await Click("ReturnQuestion");
            Expect("去年留下的一封信");await Click("HideQuestion");await Click("Menu");await Click("Write0");
            await Click("Dismiss");await Shot("files");
            await Click("Back");await Next("begin");
            await Click("Speed1");await KeyPress(Key.Space);await Frames(4);await KeyPress(Key.Space);
            await KeyPress(Key.F9);await Click("Confirm");
            Expect("去年留下的一封信");await Next("begin");await Next("works");
            await Next("auto","bank");await Next("watch");await Next("propose","franchise");
            await Next("audit","research");await Click("Next");
            Expect("货站北墙又漏了");
            await Click("HideQuestion");await Click("Tab_works");await Click("Elm");await Click("Pin");
            await Shot("works");await Click("ActionRight");await Click("Pick_deputy");
            Expect("已受理","8,000");await Shot("paid");
            await Click("Archive");await Shot("archive");await Click("OpenEntry0");await Shot("document");await Click("PaperBack");await Click("CloseSheet");
            await Click("CloseRight");await Click("CloseLeft");
            await Next("stagger","route");await Next("import");
            await Click("Next");await Shot("levy");await Click("PreviewTax");await Click("Amend2");
            Expect("2.22 万");await Click("TownNext");await Shot("tax");await Click("Amend2");await Click("ChooseTax");
            await Next("joint");await Next("read");await Next("focus","roster");await Next("yes");
            await Next("relief");await Next("open","trade");await Next("open");await Click("Next");
            await Click("HideQuestion");await Click("Tab_vote");
            bool sawFranchise=false;
            for(int page=0;page<24;page++)
            {
                if(Plain().Contains("参选条件不变"))
                {
                    sawFranchise=true;
                    await Shot("franchise-summary");
                }
                if(Maybe<Button>("DeskNext") is not {Disabled:false})break;
                await Click("DeskNext");
            }
            Must(sawFranchise,"侧栏遗漏市议员修订案或生效后的参选资格");
            await Click("Expand");await Shot("ballot");
            await Click("OpenRoll");await Click("Bench22");Expect("第 22 席");await Shot("journal");
            await Click("Session0");Expect("市议员选举权");await Click("VoteDocument");Expect("他们能选谁");
            await Shot("dossier");await Click("Related_reform");Expect("卷宗放在哪一边");
            await Click("Related_franchise");await Click("FollowVote");Expect("市议员选举权");await Click("CloseSheet");
            await Click("CloseSheet");await Click("CloseLeft");
            await Next("yes");await Next("sign","sign");await Next("ask");await Next("file");
            await Click("Reports");Expect("十一月补报","11 月");await Shot("reports");await Click("CloseSheet");
            await Click("GDP");await Click("SurveyMonth11");Expect("补报已计回十一月","103");
            await Click("InitialSurvey");Expect("缺报","100");await Shot("provisional");
            await Click("LatestSurvey");await Shot("survey");await Click("SurveyReport");
            Expect("11 月");await Click("Source0");await Click("FollowGDP");Expect("11 月");await Click("CloseSheet");
            await Click("AllCities");await Shot("cities");await Click("City4");await Click("CityBoard");await Shot("opinion");
            await Click("Poll_official");Expect("名单");await Click("Poll_expanded");await Shot("election");
            for(int i=0;i<20;i++)await Click("Local"+i);
            await Click("CloseSheet");await Click("CloseRight");
            await Next("finish");await Shot("emperor");
            await Click("Life");Expect("人物生涯","接手以前");await Click("LifeNext");Expect("去年留下的一封信");
            await Shot("career");await KeyPress(Key.Down);await KeyPress(Key.Up);await Click("LifeBack");
            GD.Print("PASS winter imperial");
            await Click("ToBorder");await Click("Role1");
            await Click("Overview");Expect("主持席与职权","尚待敕令");await Click("CloseSheet");
            await Next("collect");await Next("open");await Next("ready");
            await Next("send");await Next("post","proxy");await Next("once","clerks");
            await Next("aid","meeting");await Next("yes");await Next("field");
            await Click("Tab_tree");await Click("Expand");await Shot("admin");await Click("CloseSheet");
            await Next("read");await Next("inside","benches");await Next("restore","appeal");await Next("finish");await Shot("result");
            Expect("1,000");await Click("Morning");Expect("敲重一点","1,000 户");await Shot("door");
            await Click("Fold");await Click("AidReview");Expect("还缺一本收讫簿");
            await Shot("ledger");await Click("AidDay10");await Click("Back");await Click("ToBorder");
            await Click("Role2");await Click("Overview");Expect("印务与联络");await Click("CloseSheet");await Next("ledger");await Next("both","argument");await Next("issue","press");
            await Next("pairs");await Next("ask");await Next("sign","witness");await Click("Opinions");await Shot("letters");
            await Click("Local1");Expect("工时","工钱");await Shot("letters2");await Click("CloseSheet");await Next("hours","chalk");await Next("finish");
            await Click("ToBorder");await Click("Role3");await Shot("walk");await Click("Overview");Expect("本周的委托");await Click("CloseSheet");
            foreach(string ward in new[]{"Station","Street","Civic","Houses","Home","Elm"})
            {
                await Click("Place_"+ward);await Click("ReadStreet");if(ward=="Elm"){Expect("边街","按开门");await Shot("postman");}await Click("StreetReturn");
            }
            await Next("door");await Next("signed","client");await Next("union","proof");
            await Next("private");await Next("submit");await Next("quote");await Next("office");await Next("snack");
            await Next("door");await Next("pocket","notice-map");await Next("family");await Next("finish");
            await Click("ToBorder");await Click("Role4");await Click("SkipIntro");Expect("18 洛朗");await Click("Menu");await Click("Discard");await Click("Confirm");
            await Click("Role4");await Click("FastIntro");Expect("新添的一串钥匙");await Click("IntroNext");Expect("18 洛朗");
            await Click("Menu");await Click("Discard");await Click("Confirm");
            await Click("Role4");Expect("一封工钱");
            await Click("IntroNext");await Click("IntroPrev");await KeyPress(Key.Space);await Click("IntroNext");
            await Shot("keys");await Click("IntroNext");Expect("18 洛朗");
            foreach(string ward in new[]{"Station","Street","Civic","Houses","Elm","Home"})
            {
                await Click("Place_"+ward);await Click("ReadStreet");if(ward=="Home")Expect("抽屉");await KeyPress(Key.Escape);
            }
            await Click("Overview");Expect("一周的私事","留给自己的钱");await Click("CloseSheet");
            await Next("tea");await Shot("errand");await Next("records","road");await Next("needle","market");
            await Next("no");await Next("walk");await Next("pastry");await Next("stay","dance");await Next("note","diary");await Next("swap");await Next("thread");
            await Next("lesson");await Next("flowers","ribbon");await Next("hand");await Next("finish");
            await Click("ToBorder");await Shot("chorus");
            Expect("五段国界","木作工场");
            await Click("Afterword");Expect("维萨尔家");await Shot("siblings");
            await Click("ReviewPost");Expect("2 / 5","40 %");await Click("NewsDate1");Expect("此地已经有公报");
            await Click("NewsDate2");Expect("3 / 5");await Click("NewsRole2");Expect("倒着念");await Click("ReadNews");
            await Click("MissNews");Expect("2 / 5","错过头版");await Click("NewsDate4");await Click("NewsRole3");
            Expect("怎么称呼");await KeyPress(Key.Escape);await Shot("post");
            await Click("NewsDate5");await Click("NewsRole2");Expect("过期的号外");await Click("ReadNews");
            await Click("NewsDate6");Expect("4 / 5");await Click("NewsRole4",true);
            await Click("Cameo");await Click("NewsNext");Expect("5 / 5");await Click("NewsRole4");Expect("照旧");
            await Click("ReadNews");await Click("NewsCameo");Expect("借过");await Click("ReadNews");await Click("NewsDate9");
            Expect("已验收通车");await Click("LeavePost");Expect("维萨尔家");
            await Click("IntroNext");Expect("勘误一则");await Click("IntroNext");Expect("慢钟");await Click("IntroNext");
            await Click("IntroNext");Expect("结婚吗");await Shot("proposal");
            await Click("IntroNext");Expect("我愿意");await Click("Back");
            await Click("ToBorder");await Shot("lit");
            await Click("AidReview");Expect("带上后来补交的证词和委托");await Shot("new-material");await Click("Supplement");Expect("第八百零一户");await Click("Back");
            GD.Print("PASS winter all five");
            for(int who=0;who<5;who++)
            {
                await Click("Role"+who);await Click("ViewLife");await Click("Life_1");Expect("回看当时的原件");
                if(who==4)await Shot("diary-notes");
                int count=1;
                while(Maybe<Button>("LifeNext")!=null && count++<40)await Click("LifeNext");
                Expect("本篇尾声");await Click("LifePrev");await Click("LifeBack");await Click("Back");
            }
            GD.Print("PASS winter 5 biographies");
            await Click("Role0");await Dossier("extract");Expect("退位国策");await Shot("departure");
            await Click("IntroNext");Expect("回程的车","艾森马克");await Shot("north");await Click("DeedNext");
            if(Maybe<Button>("DeedOffer")!=null)await Click("DeedOffer");
            await Click("DeedNext");Expect("亲署退位书");await Click("DeedNext");
            await KeyPress(Key.Escape);Expect("20:30","仅可继续交接");
            await Click("DeedNext");await Click("DeedNext");await Click("DeedNext");
            Expect("有拘束力");await Shot("registered");await Click("DeedNext");Expect("21:00","继位");await Click("DeedNext");
            if(Plain().Contains("各留一份"))await Click("DeedNext");
            Expect("迟了一声","终于……");
            var openDeed=Find<Button>("DeedNext").GetGlobalRect().GetCenter();
            _viewport.PushInput(new InputEventMouseMotion{Position=openDeed,GlobalPosition=openDeed},true);
            await Frames();Expect("奥斯温·维萨尔的压力永久为0");await Shot("finally");await Click("DeedNext");
            Expect("往后交给她");await Click("IntroNext");await Click("IntroNext");
            Expect("交接日的发展树","10/120","5/90","奥斯温已退位");
            Must(Maybe<Button>("Attend")==null && Maybe<Button>("PlanRecord")==null,"退位后仍可干预");
            await Shot("frozen");await Click("Brief");await Click("CloseBrief");await Click("ExitTransfer");
            await Click("ReadRoll");await Click("VoteDocument");await Click("FollowVote");await Click("CloseSheet");await Click("Back");
            await Click("Role1");await Dossier("extract",true);await Click("IntroNext");
            Expect("回程的车");await Click("DeedNext");await Click("DeedNext");await Click("DeedNext");await Click("DeedFast");
            Expect("继位");await Click("DeedNext");if(Plain().Contains("各留一份"))await Click("DeedNext");
            Expect("这边的抽屉");await Shot("ascend");await Click("DeedNext");
            Expect("请陛下过目");await Click("SkipRest");Expect("新君的任务树","忠诚");
            await Click("Empress1");await Shot("sovereign");await Click("EarlierTree");Expect("继位前的行政树");
            Must(Maybe<Button>("Attend")==null && Maybe<Button>("PlanRecord")==null,"新君仍可操纵旧行政");
            await Click("ExitFrozen");await Click("ExitTransfer");await Click("ReadTree");await Click("Node3");await Click("PlanRecord");Expect("桌上两张价目");
            await Click("PaperBack");await Click("ReadAgain");await Click("ReviewReports");await Click("Departments1");
            Expect("财政部","社会事务部","已补发");await Shot("departments");await Click("ReturnReport");await Click("ReviewResult");
            await Click("Replay");await Click("Branch4");await Shot("fork");
            var rename=Find<LineEdit>("HistoryName");
            rename.GrabFocus();rename.SelectAll();_viewport.PushTextInput("白榆第三次冬赈复核时带上了两份后来收到的材料和一张车钱的旧存根");await Frames();
            var annotation=Find<LineEdit>("Notes");
            annotation.GrabFocus();_viewport.PushTextInput(new string('记',150));await Frames();
            Must(annotation.Text.Length==150 && rename.Text.StartsWith("白榆第三次"),"长批注输入失败");
            await Click("Branch1");await Click("Branch4");
            Must(Find<LineEdit>("Notes").Text.Length==150,"换节点后丢失批注");
            await Click("ForkNow");
            Expect("谁跟着第一班车走");await Next("books");await Next("read");await Next("inside");await Next("restore");await Next("finish");
            await Shot("alternative");await Click("ToBorder");await Click("ToBorder");
            Expect("白榆第三次");await Click("AidReview");
            Expect("两册实领户数相同");await Click("AidFork");Expect("再过一次这个冬天");await Click("Back");await Click("Records");await Shot("records");
            await Click("Group_month");await Click("Read0");await Click("Menu");await Click("Title");
            await Click("Seen");await Shot("seen");await Click("Back");
            await Click("Start");await Click("Menu");await Click("Discard");await Click("Confirm");
            await Click("Back");
            await Click("NewHistory");await Click("Confirm");await Click("Role0");
            await Click("Preferences");await Click("Auto");await Click("CloseSheet");await Click("Next");
            foreach(var step in "begin bank full watch propose audit deputy stagger import keep b joint read share no".Split(' '))
                await Click("Pick_"+step);
            await Click("PreviewBudget");Expect("原列支出","拟列支出","10,000 洛朗");
            var slider=Find<HSlider>("AllowanceSlider");
            var cursor=slider.GetGlobalRect().Position+new Vector2(slider.Size.X*.8f,slider.Size.Y/2);
            foreach(bool down in new[]{true,false})_viewport.PushInput(new InputEventMouseButton{ButtonIndex=MouseButton.Left,Pressed=down,
                GlobalPosition=cursor,Position=cursor,ButtonMask=down?MouseButtonMask.Left:0},true);
            await Frames();Must(slider.Value>10,"预算滑块没有移动");
            await Click("EvenBudget");await Click("MoreRelief");await Click("MoreRelief");
            Expect("12,000 洛朗","8,000 洛朗");await Shot("allowance");
            await Click("CloseBudget");Expect("安置 12,000");await Click("PreviewBudget");await Click("DivideBudget");
            foreach(var step in "ease relief open yes yes return ask file yes sign finish".Split(' '))await Click("Pick_"+step);
            await Click("ToBorder");await Click("Role1");
            await Click("Overview");Expect("主持席与职权","尚待敕令");await Click("CloseSheet");
            await Next("collect");await Next("open");await Next("ready");await Next("send");
            Expect("2,239","一洛朗");await Next("rush","manual");await Next("repeat");await Next("aid");
            await Next("yes");await Next("books");await Next("read");await Next("inside");await Next("restore");await Next("finish");
            Expect("999 户");await Shot("short");
            await Click("AidReview");Expect("市库留款 9 洛朗","中央尚欠 1 洛朗");await Shot("comparison");
            await Click("PublicOpinion");Expect("999 户","白榆","全国支持");
            await Click("Given1");await Click("Short1");await Click("SamplePoll1");
            Expect("800 户","20 户");await Shot("support");await Click("SurveyLocalNext");await Click("SurveyLocalPrev");
            await Click("Given2");await Click("Short2");await Click("ChangeStudy");await Click("Exhibit3");await Click("Permit0");
            Must(Maybe<Button>("Inquiry_start")==null,"决裂前可专查");await Click("Permit1");
            foreach(var move in "receipt start finish trace".Split(' '))await Click("Inquiry_"+move);
            Expect("回单只证明");Must(Maybe<Button>("Inquiry_refer")==null,"公开立约被查成换票");await Shot("payee");
            await Click("Inquiry_close");Expect("有他一笔");await Click("FileAudit");await Click("BackToAccounts");
            await Click("Morning");Expect("找不开","999 户");await Shot("coin");
            await Click("OtherMorning");Expect("对照    /    实领 1,000 户");await Click("OtherMorning");Expect("找不开");
            await Click("CloseMorning");Expect("市库留款 9 洛朗");
            await Click("AidDay0");Expect("待复核");await Click("DayLater");Expect("12 月 2 日");await KeyPress(Key.Left);
            await Click("AidDay24");await Shot("december");await Click("AidDay30");await Click("NextCase");await Shot("day30");
            await Click("DayLater");Expect("中央尚欠 1 洛朗");await Click("OlderCase");await Click("Back");
            await Click("ToBorder");await Click("Role1");
            await Click("ReviewReports");await Click("Departments1");Expect("中央尚欠 1 洛朗","市库留款 9 洛朗");await Shot("reconcile");
            await KeyPress(Key.Escape);await Click("Back");await Click("Role0");
            await Dossier("publish");await Click("Back");await Click("ReadRoll");await Shot("review");await Click("CloseSheet");await Click("Back");
            await Click("Back");
            await Alternate();
            await Click("Trials");await Click("Test_news");await Click("NewsGate0");await Click("NewsSiblings",true);
            await Click("NewsGate2");Expect("另解锁真结局");await Click("NewsSiblings");Expect("两把椅子还在");
            await Click("ReadNews");await Click("LeavePost");await Receipts();await IndexAndExercises();await NegotiationRoom();await FiveWitnesses();await Shot("supply");await Click("Set_roster0");await Click("Set_credit1");
            await Click("Test_relief");await Click("Set_probe1");await Shot("relief");
            await Click("Test_projects");
            foreach(var step in "rail private share start both next deliver next spur next next next inspect".Split(' '))await Click("Decide_"+step);
            await Shot("bridge");
            foreach(var step in "account shop credit repay".Split(' '))await Click("Decide_"+step);
            await Shot("shop");
            await Click("Test_vote");Expect("未能开议");await Click("AbstainCase");Expect("中央通过");
            await Click("TieCase");await Click("CastYes");await Shot("division");await Click("CastNo");Expect("议会否决");
            await Click("Test_decade");Expect("1037");await Shot("decade");await Click("Set_shock2");await Click("Set_mode2");
            await Click("Test_season");await Click("Quarter_rush");await Click("Quarter_rush");
            Must(!Plain().Contains("镀金的时代"),"概览未打开时提示转段");await Click("Badge");Expect("镀金的时代");await Shot("season");
            await Click("Quarter_more");await Click("Quarter_more");await Click("Badge");Expect("黄金年代");
            await Click("Test_mandate");await Click("Decide_rail");await Click("Decide_start");
            Expect("谷桥算在哪一份预算里");await Shot("mandate");
            await Click("HideDraft");await Click("SaveTrial1");await Click("Dismiss");await Click("OpenDraft");
            await Click("Decide_finance");Expect("先把三份预算并排");await Click("LoadTrial1");await Click("Confirm");
            await Click("Decide_finance");await Click("Decide_resume");Expect("邻城负担");await Click("Decide_present");await Click("Decide_unsigned");
            await Click("RestartDecree");await Click("Decide_crown");await Click("Decide_review");
            await Shot("reform");await Click("Decide_withdraw");Expect("执行 1 次");
            await Click("RestartDecree");await Click("Decide_speaker");await Click("Decide_handover");await Click("Decide_council");
            await Click("Test_ending");await Click("Decide_found");await Click("Decide_one");await Click("Decide_confirm");
            await Click("TakeBack",true);await Click("ByProxy");await Shot("delegate");Expect("系统续办");
            await Click("AlternateEnd");Expect("议会解散");await Click("RestartDecree");
            await Click("Decide_ban");await Click("Decide_confirm");await Click("Decide_free");await Click("PreviewBan");Expect("只读","请公主出面","未完的冬赈案");
            for(int i=0;i<14;i++)await Click("BanNode"+i);
            await Shot("crisis-plans");await Click("CloseBan");await Click("Decide_return");
            await Click("Decide_finish");await Shot("ban");await Click("Direct");await Click("Decide_cancel");
            await Click("Test_chancellor");await Shot("chancellor");
            foreach(string step in "draft start nominate advance executive advance".Split(' '))await Click("Decide_"+step);
            Expect("她要把钥匙交给谁");await Shot("draft-third");await KeyPress(Key.Space);await KeyPress(Key.F5);
            await Click("Dismiss");await Click("Decide_confirm");Expect("40 / 70 日","已扣 0.80");await Click("SaveTrial2");
            await Click("Dismiss");await Click("Decide_advance");Expect("两张请柬");await KeyPress(Key.F9);await Click("Confirm");
            Expect("她要把钥匙交给谁");await Click("HideDraft");Expect("皇帝提名","掌行政实权","待答");
            await Click("LoadTrial2");await Click("Confirm");Expect("由皇帝提出，议会确认","已扣 0.80");
            await Click("Decide_advance");await Click("Decide_leave");Expect("已定稿","未生效");await Shot("draft-final");
            foreach(string step in "finish propose pass normal withdraw promise vote open sign seal publish effective".Split(' '))await Click("Decide_"+step);
            await Click("RestartDecree");
            foreach(var step in "votes former abstain".Split(' '))await Click("Decide_"+step);
            await Click("TakeBack",true);await Click("RestartDecree");
            foreach(var step in "votes normal withdraw promise vote".Split(' '))await Click("Decide_"+step);
            await Shot("consent");
            foreach(var step in "open sign seal publish effective file auto all execute close".Split(' '))await Click("Decide_"+step);
            await Shot("appointment");await Click("RestartDecree");
            foreach(var step in "document risk joint b force replace short execute topup close".Split(' '))await Click("Decide_"+step);
            await Shot("countersign");
            await Click("Test_ministry");await Shot("ministry");
            foreach(string route in new[]{"executive pilot local both keep","executive agenda council crown temporary",
                "limited bill relief submit schedule tie yes seal effect","decree staff order leave alone"})
            {
                await Click("RestartDecree");
                foreach(string step in route.Split(' '))await Click("Decide_"+step);
                await Shot("office-"+route.Split(' ')[1]);
            }
            await Click("Test_confidence");await Shot("confidence");
            foreach(string route in new[]{"cabinet government motion explain vote","cabinet government motion wait vote reform tie final propose confirm order effect witness",
                "executive minister wait vote handover","cabinet government stake pass wait vote replace promise final remind late",
                "cabinet government motion wait vote reform vacancy final close"})
            {
                await Click("RestartDecree");
                foreach(string step in route.Split(' '))await Click("Decide_"+step);
                await Shot("confidence-"+route.Split(' ')[^1]);
            }
            await Click("Test_transfer");Expect("21:00","忠诚");await Click("Set_registry1");Expect("尚缺中央议会登记");
            await Click("Set_deedTime6");await Click("Set_regime2");Expect("失权记录保留");await Shot("handover");
            await Click("Set_regime3");Expect("握有实权");await Click("Set_regime4");
            await Click("Set_deedCause3");Expect("系统续办","过渡兼任");await Click("HandPage1");Expect("40%");await Shot("railroad");
            await Click("Set_ledgerTime4");Expect("待验收");await Click("Set_ledgerTime5");Expect("已通车");
            await Click("HandPage2");Expect("压力 82","下限 75");
            await Click("PressureRest");await Click("PressureRest");await Click("PressureMonth");Expect("压力 75");await Shot("pressure");
            await Click("Set_pressureStart1");await Click("PressureRest");Expect("压力 70");
            await Click("PressureRest");Expect("压力 58");await Click("PressureRest");Expect("压力 56");
            await Click("PressureGive");await Click("PressureBlow");await Click("PressureReset");
            for(int chapter=2;chapter<=5;chapter++)await Click("Set_pressureStart"+chapter);
            await Click("HandPage3");await Click("Set_balance3");await Click("PressureWait");Expect("被迫退位");
            await Click("PressureAgain");await Click("PressureOffer");Expect("主动退位");await Shot("offer");
            await Click("HandPage0");GD.Print("PASS winter pressure and succession");
            foreach(string tab in new[]{"economy","politics","office"})
            {
                await Click("Test_"+tab);
                if(tab=="politics" && Maybe<Button>("CasesNext")!=null)
                {
                    await Click("CasesNext");await Shot(tab);await Click("CasesPrev");
                }
                int n=0;
                while(Maybe<Button>("NextTrial")!=null)
                {
                    Must(++n<100,"对照项目循环");
                    await Click("NextTrial");if(n==1 && tab!="politics")await Shot(tab);
                }
                GD.Print($"PASS winter {tab} {n+1} comparisons");
            }
            await Click("Back");
            GD.Print("PASS winter fork and comparisons");
            // 仅破坏本轮自动检查自己生成的临时副本，模拟上次续玩档内容被截断。
            string temporary=Path.GetFullPath(checkFolder);
            Must(Directory.GetParent(temporary)!.FullName==Path.GetFullPath(WinterGame.CheckPath()).TrimEnd(Path.DirectorySeparatorChar)
                && Path.GetFileName(temporary).StartsWith("winter-",StringComparison.Ordinal),"检查存档目录不独立");
            var scratch=Path.Combine(temporary,"resume.json");
            Must(System.IO.File.Exists(scratch) && System.IO.File.Exists(scratch+".bak"),"缺少本轮检查副本");
            System.IO.File.WriteAllText(scratch,"{");
            await Click("Start");Expect("备份");await Click("Return");
            await Click("Load");await Click("Read0");Expect("旧续玩档损坏","去年留下的一封信");
            await Click("Dismiss");await Click("HideQuestion");await Click("Menu");await Click("Title");
            await Click("Start");Expect("去年留下的一封信");
            GD.Print("PASS winter recover damaged resume");
            Must(_overflows.Count==0,$"发现 {_overflows.Count} 处文字或按钮超界");
            GD.Print($"NOLAN_WINTER_PLAYTHROUGH_OK {_actions} UI clicks");
            root.GetTree().Quit();
        }
        catch(Exception ex)
        {
            GD.PushError($"冬赈交互失败，第 {_actions} 次点击。{ex}");
            root.GetTree().Quit(1);
        }
    }
}
