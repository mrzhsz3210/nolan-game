using Godot;
using Nolan.Content.Winter;
using Nolan.Core.Winter;
using Nolan.Game.Interface;
using Nolan.Persistence;
using static Nolan.Core.Winter.WinterTime;
using static Nolan.Game.Interface.Ui;
using File = System.IO.File;
using Environment = System.Environment;

namespace Nolan.Game.Winter;

public partial class WinterGame : Control
{
    private enum Place { Cover, Guide, Borders, Before, Later, OldFile, CaseDesk, Hearing, Transfer, Certificate, NewCrown, Frozen, Collection, Map, Ending, Chorus, AidReview, AfterStudy, StreetEnding, Inspect, Career, News, Negotiation, Slots, Fork, Trials, Catalogue, Samples }
    private Reading? _entry;
    private bool _brief;
    private Departure? _retirement;
    private Place _screen = Place.Cover, _return;
    private readonly Ui _ui = new();
    private readonly Dictionary<string, Texture2D> _pictures = new();
    private readonly WinterPack _book = WinterLibrary.Load();
    private WinterSession _play = null!;
    private WinterSaves _saves = null!;
    private Control _root = null!;
    private bool _reload, _ready, _question, _check, _restoreQuestion;
    private string _notice = "", _full = "", _drawer = "";
    private string _slotMode = "manual", _trial = "supply";
    private int _city = -1, _page, _origin=2, _node, _monthLast, _trialRow;
    private readonly HashSet<int> _pins = new();
    private int _leftPage, _sectionIndex;
    private bool _cityFront, _edges = true, _readThrough;
    private double _accum;
    private Role _from, _archiveRole;
    private Atlas? _atlas;
    private WinterCamera _camera = new();
    private float W => Mathf.Max(1280,Size.X);
    private float H => Mathf.Max(720,Size.Y);
    private PlayerView V => _play.View();
    private string _settings = "";
    private string _confirm = "";
    private Action? _accept;
    private LineEdit? _nameBox, _noteBox;
    private string _forkName="",_forkNote="";
    private static readonly string[] Numerals = ["Ⅰ","Ⅱ","Ⅲ","Ⅳ","Ⅴ"];
    private static readonly Color Dark = new("0b1820"), Deep = new("122831"), Fern = new("296158"),
        Lichen = new("87c8af"), Dull = new("9eafad"), Cream = new("f5e7ca"), Rose = new("c87452"),
        Ochre = new("a48048"), Olive = new("3b5149"), Charcoal = new("253437");
    private static readonly Color Tint = new("13262f"), Dim = new("253d44");
    public override void _Ready()
    {
        _check = OS.GetCmdlineUserArgs().Contains("--check-winter");
        var folder = _check ? System.IO.Path.Combine(CheckPath(),"winter-"+WinterSaves.NewKey()) :
            ProjectSettings.GlobalizePath("user://white-elm-winter");
        _saves=new(folder,_book);
        _settings=System.IO.Path.Combine(folder,"settings.cfg");
        if (File.Exists(_settings))
        {
            var config = new ConfigFile();
            if(config.Load(_settings)==Error.Ok)
            {
                _edges=config.GetValue("map","edge",true).AsBool();
                _readThrough=config.GetValue("play","auto",false).AsBool();
            }
        }
        Theme=_ui.Theme();
        GetWindow().FocusExited+=AutoPause;
        Resized+=Refresh;
        _ready=true;
        _play=WinterSession.Create(_book,WinterSaves.NewKey());
        Refresh();
        GD.Print("NOLAN_WINTER_READY");
        if(_check) new Checks.WinterTraversal(this,folder).Run();
    }
    internal static string CheckPath()
    {
        var home = OS.HasFeature("editor") ? ProjectSettings.GlobalizePath("res://../artifacts/checks") :
            System.IO.Path.Combine(System.IO.Path.GetDirectoryName(OS.GetExecutablePath())!,"../checks");
        return System.IO.Directory.CreateDirectory(home).FullName;
    }

    private void AutoPause()
    {
        if(_screen==Place.Hearing && _caseAuto && !_check){_caseAuto=false;Refresh();}
        if(_screen==Place.Map && _play.Active?.Playing==true && !_check)
        {
            _play.Play(false);
            ResumePoint();
            Refresh();
        }
    }

    public override void _Notification(int what)
    {
        if(what==NotificationWMCloseRequest && _ready && !_check && _play.Active != null) ResumePoint();
    }

    private void Settings()
    {
        if(_check)return;
        try
        {
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(_settings)!);
            var cfg=new ConfigFile();
            cfg.SetValue("map","edge",_edges);
            cfg.SetValue("play","auto",_readThrough);
            if(cfg.Save(_settings)!=Error.Ok) _notice="偏好未能保存";
        }
        catch(IOException){_notice="偏好未能保存";}
    }

    private void Refresh() => _reload=true;
    private void ShowPage(Place page)
    {
        _readingStreet=false;_budgetOpen=false;_zoomPlate="";_reading="";_taxOpen=false; _brief=false;_banIndex=-1; _entry=null; _litReport=null; _screen=page; _page=0; _notice=""; _confirm=""; _accept=null;
        _full="";_drawer="";_city=-1; _leftPage=0; _sectionIndex=0;_question=false;
        _atlas=null;
        Refresh();
    }
    private void RedrawAll()
    {
        _reload=false;_draftPopup=false;
        if(_screen==Place.Fork)ReadForkFields();
        _atlas=null;_monthBar=null;_nameBox=null;_noteBox=null;
        if(_root!=null){RemoveChild(_root); _root.QueueFree();}
        _root=this.Put(new Control { Name="Page" }).Fill();
        Mat(_root,Dark).Fill();
        switch(_screen)
        {
            case Place.Cover: Cover();break;
            case Place.Guide: Guide();break;
            case Place.Borders: Borders();break;
            case Place.Before:
            case Place.Later:
            case Place.Transfer: Before();break;
            case Place.OldFile: OldFileEvent();break;
            case Place.CaseDesk: CaseDesk();break;
            case Place.Hearing: CaseRoom();break;
            case Place.Certificate: Certificate();break;
            case Place.NewCrown: NewCrown();break;
            case Place.Frozen: Frozen();break;
            case Place.Collection: Collection();break;
            case Place.Map: Desk(V);break;
            case Place.Ending: CaseEnding(false);break;
            case Place.Chorus: CaseEnding(true);break;
            case Place.AidReview: ReviewTable();break;
            case Place.AfterStudy: WinterAfterStudy();break;
            case Place.StreetEnding: NewYearMorning();break;
            case Place.Slots: Slots();break;
            case Place.Fork: ForkPage();break;
            case Place.Trials: Trials();break;
            case Place.Catalogue: TopicIndex();break;
            case Place.Samples: ReadSamples();break;
            case Place.Inspect: Inspect();break;
            case Place.Career: Career();break;
            case Place.News: PostOffice();break;
            case Place.Negotiation: Negotiation();break;
        }
        if(_taxOpen && _play.Fiscal(_assessed) is {} tax)TaxPanel(tax);
        if(_budgetOpen && _play.Active?.Pending=="budgetPlan")DraftAllowance();
        if(_zoomPlate!="")SeePicture();
        if(_notice.Length>0)
        {
            float width=Math.Min(760,W-60);
            var bar=Mat(_root, new Color("623c30"),Rose,3).At((W-width)/2,6,width,43);
            Txt(bar,_notice,16,Paper,12,0,width-62,43).ClipText=true;
            Btn(bar,"Dismiss","×",width-48,3,42,36,()=>{_notice="";Refresh();},Tone.Subtle);
        }
        if(_confirm!="")
        {
            var shield=Mat(_root,new Color(Dark,.83f)).Fill();shield.MouseFilter=MouseFilterEnum.Stop;
            var card=Mat(shield,Deep,Ochre,4).At((W-534)/2,(H-252)/2,534,252);
            Txt(card,"请确认",24,Gold,34,22,460,38,_ui.Serif);
            Para(card,_confirm,18,Paper,34,73,466,94);
            Btn(card,"Return","返回",34,179,210,46,Cancel);
            Btn(card,"Confirm","确认",266,179,234,46,()=>{var go=_accept; Cancel();go?.Invoke();},Tone.Primary);
        }
    }
    private void Confirm(string question,Action yes){if(_play.Active?.Playing==true)_play.Play(false);_confirm=question;_accept=yes;Refresh();}
    private void Cancel(){_confirm="";_accept=null;Refresh();}
    private void Warning(string text){_notice=text;Refresh();}
    private void TryWrite(Action action)
    {
        try{action();}
        catch(Exception ex)when(ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
        { Warning("未能写入存档，当前进度仍在。"+ex.Message); }
    }
    private void ResumePoint() => TryWrite(()=>_saves.Save("resume",_play.Capture()));
    private void StartNew()
    {
        _play=WinterSession.Create(_book,WinterSaves.NewKey(),_check?2UL:(ulong)Random.Shared.NextInt64(),_origin,
            _origin==2 ? "白榆的第一个冬天" : _origin==1 ? "第二份清册" : "厂舍门外");
        ShowPage(Place.Borders);
    }

    private void OpenRole(Role r, bool prologueRead=false)
    {
        if(!_play.CanStart(r)) return;
        if(r==Role.Mathilde && !prologueRead && !_play.MustRevisit(r))
        {
            ShowPage(Place.Before);
            return;
        }
        var turn=_play.Start(r);
        if(!turn.Accepted){Warning(turn.Feedback);return;}
        EnterMap();ResumePoint();
        if(r>=Role.Celestin){Forward();_question=false;}
    }
    private void EnterMap()
    {
        _pins.Clear(); _visit=""; _camera=new();_accum=0;
        ShowPage(Place.Map);
        _question=_play.Active?.Pending!=null;
        _monthLast=_play.Active?.DeliveredReports??0;
    }

    private void Settle(Turn turn,bool fromClock=false)
    {
        if(!turn.Accepted){ Warning(turn.Feedback);return;}
        foreach(var month in turn.Months) TryWrite(()=>_saves.Month(month));
        var now=_play.Active;
        if(now==null)
        {
            ShowPage(Place.Ending);
            TryWrite(()=>_saves.Milestone(_play.Capture()));
            ResumePoint();
            return;
        }
        if(now.Pending!=null)
        {
            _question=true;_entry=null;_taxOpen=false;_brief=false;
            _full="";_page=0;
            _accum=0;
        }
        if(!fromClock || turn.Months.Length>0 || now.Pending!=null) ResumePoint();
        Refresh();
    }
    private void Pick(string id,string value,int serial)
    {
        _visit="";
        var turn=_play.Answer(id,value,serial);
        if(!turn.Accepted){Warning(turn.Feedback); return;}
        _question=false;
        Settle(turn);
        if(_play.Active is {} c && (_readThrough || c.Role>=Role.Celestin))
        {
            Forward();
            if(c.Role>=Role.Celestin && !_readThrough && _play.Active?.Pending is not ("celestinEnd" or "mathildeEnd") && !V.Offstage)
                _question=false;
        }
    }
    private void Forward()
    {
        if(_play.Active==null || _confirm!="" || _full!="")return;
        if(_play.Active.Pending!=null){_question=true;Refresh();return;}
        Settle(_play.Next());
    }
    private void Toggle()
    {
        if(_play.Active is not {} c || c.Pending!=null||c.Role>=Role.Celestin)return;
        _play.Play(!c.Playing);
        if(c.Playing)ResumePoint();
        Refresh();
    }
    private void Speed(int value)
    {
        if(_play.Active is not {} c || c.Role>=Role.Celestin || c.Pending!=null)return;
        _play.Play(c.Playing,value);
        Refresh();
    }
    private void Back()
    {
        if(_confirm!=""){Cancel();return;}
        if(_zoomPlate!=""){_zoomPlate="";Refresh();return;}
        if(_readingStreet){_readingStreet=false;Refresh();return;}
        if(_draftPopup){_foldedDraft=true;Refresh();return;}
        if(_budgetOpen){_budgetOpen=false;ResumePoint();Refresh();return;}
        if(_taxOpen){_taxOpen=false;Refresh();return;}
        if(_brief){_brief=false;Refresh();return;}
        if(_banIndex>=0){_banIndex=-1;Refresh();return;}
        if(_entry!=null){_entry=null;Refresh();return;}
        if(_screen==Place.Hearing || _screen==Place.CaseDesk){LeaveHearing();return;}
        if(_screen==Place.Negotiation){LeaveNegotiation();return;}
        if(_screen==Place.News){ReturnFromNews();return;}
        if(_screen==Place.Career){if(_careerReturn==Place.Inspect)ReadRole(_careerWho);else ShowPage(_careerReturn);return;}
        if(_screen==Place.Later){ShowPage(Place.Chorus);return;}
        if(_screen==Place.StreetEnding){ShowPage(_streetOrigin);return;}
        if(_screen==Place.AfterStudy){if(_voteStory){_voteStory=false;Refresh();}else ShowPage(Place.AidReview);return;}
        if(_screen==Place.AidReview){ShowPage(_aidOrigin);return;}
        if(_screen==Place.Certificate && DeedInForce)return;
        if(_screen is Place.OldFile or Place.Transfer or Place.Certificate){ReadRole(_archiveRole);return;}
        if(_screen==Place.NewCrown){FinishTransfer();return;}
        if(_screen==Place.Frozen)
        {
            if(_archiveRole==Role.Ilena)ShowPage(Place.NewCrown);
            else FinishTransfer();
            return;
        }
        if(_full=="enclosures" && _litReport is {} parent)
        {
            OpenMonth(_screen==Place.Inspect?_play.Read(_archiveRole):V,PeriodOf(parent));return;
        }
        if(_screen==Place.Catalogue){ShowPage(Place.Trials);return;}
        if(_screen==Place.Samples){QuitSamples();return;}
        if(_screen==Place.Slots || _screen==Place.Trials){ShowPage(_return);_question=_screen==Place.Map && _restoreQuestion && _play.Active?.Pending!=null;return;}
        if(_screen==Place.Map)
        {
            if(_question)_question=false;
            else if(_full!=""){_full=""; _page=0;}
            else if(_city!=-1 && (_cityFront || _drawer==""))_city=-1;
            else if(_drawer!="")_drawer="";
            else {OpenSlots("manual");return;}
            Refresh();return;
        }
        if(_screen==Place.Cover){Confirm("离开这场试演？已写入的存档仍可继续。",()=>GetTree().Quit());return;}
        ShowPage(_screen is Place.Borders or Place.Collection or Place.Guide? Place.Cover:Place.Borders);
    }
    public override void _Input(InputEvent input)
    {
        if(!_ready || input is not InputEventKey key || !key.Pressed || key.Echo)return;
        if(key.Keycode==Key.Escape) Back();
        else if(_zoomPlate!="")return;
        else if(_screen==Place.Cover && _confirm=="" && key.Keycode==Key.F1)ShowPage(Place.Guide);
        else if(_screen==Place.Career && key.Keycode is Key.Up or Key.Down)
            MarkNote(_page+(key.Keycode==Key.Down?1:-1));
        else if(_screen==Place.News)NewsKey(key.Keycode);
        else if(_screen==Place.Negotiation && !_negChoose)
        {
            if(key.Keycode is Key.F5 or Key.F9)NegotiationFile(key.Keycode==Key.F9);
            else if(CurrentNegotiation?.Locked==true && key.Keycode is Key.Pageup or Key.Pagedown or Key.Left or Key.Right)
                PageTo(_leaf+(key.Keycode is Key.Pageup or Key.Left?-1:1));
        }
        else if(_screen==Place.Samples)SampleKey(key.Keycode);
        else if(_screen==Place.Catalogue)
        {
            if(key.Keycode is Key.Left or Key.Pageup)TurnIndex(-1);
            else if(key.Keycode is Key.Right or Key.Pagedown)TurnIndex(1);
            else if(key.Keycode==Key.Down)ChooseIndex(_topic+1);
            else if(key.Keycode==Key.Up)ChooseIndex(_topic-1);
            else if(key.Keycode is Key.Enter or Key.KpEnter)TryTopic();
        }
        else if(_screen==Place.Guide)
        {
            if(key.Keycode is Key.Enter or Key.KpEnter or Key.Right or Key.Pagedown)GuideNext();
            else if(key.Keycode is Key.Left or Key.Pageup && _page>0){_page--;Refresh();}
        }
        else if(InExercise && _confirm=="" && key.Keycode is Key.F5 or Key.F9)
        {
            if(key.Keycode==Key.F5)StoreTrial(1);else RestoreTrial(1);
        }
        else if(_screen==Place.Certificate && _confirm=="")DeedKey(key.Keycode);
        else if(_screen==Place.Hearing && _confirm==""){CaseKey(key.Keycode);}
        else if(_screen==Place.OldFile && _confirm=="")
        {
            if(key.Keycode is Key.Pageup or Key.Pagedown or Key.Left or Key.Right)
                PageTo(_leaf+(key.Keycode is Key.Left or Key.Pageup?-1:1));
            else if(key.Keycode is Key.Enter or Key.KpEnter or Key.Space)LegacyContinue();
        }
        else if(_readingStreet)
        {
            if(key.Keycode is Key.Enter or Key.KpEnter or Key.Space)Back();
            else if(key.Keycode is Key.Left or Key.Right)PageTo(_leaf+(key.Keycode==Key.Left?-1:1));
        }
        else if(_confirm=="" && !_taxOpen && !_budgetOpen && (_entry!=null || _question || _screen is Place.Ending or Place.Chorus or Place.StreetEnding or Place.Career) && _leafCount>1 &&
            key.Keycode is Key.Left or Key.Right or Key.Pageup or Key.Pagedown)
            PageTo(_leaf+(key.Keycode is Key.Left or Key.Pageup?-1:1));
        else if(_screen==Place.StreetEnding && key.Keycode is Key.Enter or Key.KpEnter or Key.Space)
        {
            if(_leaf<_leafCount-1)PageTo(_leaf+1);else Back();
        }
        else if(_brief)return;
        else if(_screen==Place.AidReview && key.Keycode is Key.Left or Key.Right)
            TurnLedger(_dayOfReview+(key.Keycode==Key.Left?-1:1));
        else if(_screen is Place.Before or Place.Later or Place.Transfer && key.Keycode is Key.Enter or Key.KpEnter or Key.Space or Key.Right)IntroNext();
        else if(_screen is Place.Before or Place.Later or Place.Transfer && key.Keycode==Key.Left && _page>(_screen==Place.Transfer?1:0)){_page--;Refresh();}
        else if(_confirm!="" || _screen!=Place.Map)return;
        else if(key.Keycode==Key.F5) {TryWrite(()=>_saves.Save("manual1",_play.Capture())); if(_notice=="")Warning("已保存至手动档一");}
        else if(key.Keycode==Key.F9 && _saves.Has("manual1"))Confirm("载入手动档一？当前进度会另外暂存。",()=>LoadSlot("manual1"));
        else if(_entry!=null || _taxOpen || _budgetOpen)return;
        else if(key.Keycode==Key.Space)Toggle();
        else if(key.Keycode is Key.Enter or Key.KpEnter) {if(!_question)Forward();}
        else if(!_question && key.Keycode is >=Key.Key1 and <=Key.Key3)Speed(new[]{1,4,12}[(int)key.Keycode-(int)Key.Key1]);
        else return;
        GetViewport().SetInputAsHandled();
    }
    public override void _Process(double delta)
    {
        if(!_ready)return;
        if(_reload && !Input.IsMouseButtonPressed(MouseButton.Left))RedrawAll();
        if(_screen==Place.Hearing && _confirm=="")
        {
            if(!_casePopup && _zoomPlate=="")_atlas?.Move(delta,_edges);
            CaseClock(delta);
            return;
        }
        if(_screen!=Place.Map || _confirm!="" || _play.Active is not {} ch) return;
        if(_atlas!=null && !_question && !_taxOpen && _full=="")_atlas.Move(delta,_edges);
        if(!ch.Playing || ch.Pending!=null)return;
        _accum+=Math.Min(.2,delta)*Day*ch.Speed;
        int step=(int)_accum;
        if(step<1)return;
        _accum-=step;
        var t=_play.AdvanceTo(ch.Minute + step);
        if(_monthBar!=null && _play.Active is {} after)_monthBar.Size=new(183*Progress(after.Minute),4);
        if(!t.Accepted || t.Months.Length>0 || _play.Active?.Pending!=null)Settle(t,true);
        else if(ch.Minute/(Day/2) != _play.Active!.Minute/(Day/2))Refresh();
    }
}
