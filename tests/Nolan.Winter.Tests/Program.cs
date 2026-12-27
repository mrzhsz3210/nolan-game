using System.Text.Json;
using Nolan.Content.Winter;
using Nolan.Core.Winter;
using Nolan.Persistence;
using Nolan.Core.Winter.Office;
using static Nolan.Core.Winter.Role;
using static Nolan.Core.Winter.WinterTime;

var pack = WinterLibrary.Load();
if(args is ["--mix"])
{
    WinterPermutationChecks.Run(pack,512);
    return;
}
if(args is ["--study"] or ["--study","--check"])
{
    WinterStudy.Create(pack,args.Length==2);
    return;
}
string saveRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../artifacts/checks/slices/"+ WinterSaves.NewKey()));
var storage = new WinterSaves(saveRoot,pack);
var allScenes = new HashSet<string>();
var allReplies = new HashSet<string>();
var count = 0;
void Test(string name, Action game)
{
    game();
    Console.WriteLine($"PASS {++count,2}  {name}");
}
static void Must(bool ok,string why="检查失败")
{
    if(!ok) throw new InvalidOperationException(why);
}
WinterSession New(ulong seed=2, int origin=2) => WinterSession.Create(pack,WinterSaves.NewKey(),seed,origin);
string Text(object o) => JsonSerializer.Serialize(o,new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
void Advance(WinterSession s,string? expected=null,bool persist=false)
{
    var turn=s.Next();
    Must(turn.Accepted,turn.Feedback);
    if(persist) foreach(var w in turn.Months) storage.Month(w);
    var e=s.View().Scene!;
    Must(e!=null && (expected==null || e.Id==expected),$"{e?.Id} vs {expected}");
    allScenes.Add(e!.Id);
    Must(!e.Body.Contains('{') && e.Choices.Any(o=>o.Allowed),e.Id);
}
void Choose(WinterSession s,string? choice=null)
{
    var v=s.View();
    var e=v.Scene!;
    allScenes.Add(e.Id);
    var key=choice ?? e.Choices.First(o=>o.Allowed).Id;
    int n=s.Capture().Serial;
    var result=s.Answer(e.Id,key,n);
    Must(result.Accepted,$"{e.Id} {key} {result.Feedback}");
    allReplies.Add(e.Id+"/"+key);
    Must(!s.Answer(e.Id,key,n).Accepted,"重复作答");
}
void Run(WinterSession s,Role role,Dictionary<string,string>? policies=null,bool persist=false)
{
    if(s.Active==null) Must(s.Start(role).Accepted);
    int i=0;
    while(s.Active!=null)
    {
        Must(s.Active.Role==role && i++<44);
        if(s.Active.Pending==null) Advance(s,persist:persist);
        var e=s.View().Scene!;
        Choose(s,policies?.GetValueOrDefault(e.Id));
    }
    if(persist)storage.Milestone(s.Capture());
}
WinterSession Seek(Role role,string id,Dictionary<string,string>? choices=null,ulong seed=2)
{
    var s=New(seed);
    if(role!=Oswin)Run(s,Oswin,choices);
    Must(s.Start(role).Accepted);
    while(s.Active!=null)
    {
        Advance(s);
        var key=s.Active.Pending!;
        if(key==id) return s;
        Choose(s,choices?.GetValueOrDefault(key));
    }
    throw new Exception("未到达 "+id);
}
Test("五人的状态说明来自已发生的事，查阅不推进、不授予别人的卷宗",()=>{
    var s=New();
    Must(s.CurrentConditions()==null);
    foreach(var who in Enum.GetValues<Role>())
    {
        Must(s.Start(who).Accepted);
        while(s.Active!=null)
        {
            Advance(s);
            var state=s.Capture();
            var detail=s.CurrentConditions()!;
            Must(s.Capture()==state);
            Must(detail.Lines.All(line=>line.Text.Length>0 && !line.Text.Contains('{') &&
                (line.Record==null || s.View().Archive.Any(a=>a.Record==line.Record))));
            Must(detail.Lines.Last().Text==pack.Person(who).Past);
            if(s.Active.Pending=="decree")Must(Text(detail).Contains("尚未生效"));
            if(s.Active.Pending=="priority")Must(Text(detail).Contains("已减 56"));
            if(s.Active.Pending=="route")Must(Text(detail).Contains("已减 8"));
            if(s.Active.Pending=="waitSeal")Must(Text(detail).Contains("尚待敕令"));
            if(s.Active.Pending=="prepare")Must(Text(detail).Contains("主持中央政务"));
            if(who>=Karla)Must(!Text(detail).Contains("政治点"));
            Choose(s);
        }
        Must(s.CurrentConditions()==null);
    }
});
Test("同刻交接，缺件、迟登、顺位、亲署经过、先行失权与实权继位",SuccessionChecks.Check);
Test("科研与两笔旧借款在正卷内按分钟核算，跨日不重复",()=>{
    var s=Seek(Oswin,"study");Choose(s,"audit");
    Must(s.Ledger()!.Research==0);
    Must(s.AdvanceTo(At(501,12)).Accepted && s.Ledger()!.Research==19.35m);
    var saved=WinterSession.Restore(pack,s.Capture());
    Must(saved.AdvanceTo(At(731,23,59)).Accepted && saved.Ledger()!.Research<3600);
    Must(saved.AdvanceTo(At(801)).Accepted && saved.Ledger()!.Research==3600m);
    Advance(saved,"yard");Choose(saved,"deputy");
    Must(saved.Ledger()!.AccruedInterest==0m);
    Must(saved.AdvanceTo(At(901,12)).Accepted);
    var loan=saved.Ledger()!;
    Must(loan.AccruedInterest==.45m && loan.Loans.Select(d=>d.Accrued).SequenceEqual([.28m,.17m]));
    Must(WinterSession.Restore(pack,saved.Capture()).Ledger()!.AccruedInterest==.45m);
});
Test("同案答复跨两篇只发一次，三条历史各自送达，失损回执原样保留",()=>{
    foreach(string choice in new[]{"seal","extract","publish"})
    {
        var s=New();var id=s.Capture().Id;
        Must(storage.ReadDecision(id)=="");
        storage.FileDecision(id,choice);
        var subsequent=new WinterSaves(saveRoot,pack);
        Must(subsequent.ReadDecision(id)==choice);
        bool blocked=false;
        try{subsequent.FileDecision(id,choice=="publish"?"extract":"publish");}
        catch(InvalidDataException){blocked=true;}
        Must(blocked && storage.ReadDecision(id)==choice);
        subsequent.FileDecision(id,choice);
        var view=Nolan.Core.Winter.Politics.WinterCabinet.OldFile(subsequent.ReadDecision(id),5);
        Must(view.StoryComplete && !view.CanProveDeathTime && view.FamilyCanCiteOrder==(choice=="publish"));
        Must(view.FamilyCanCiteExtract==(choice=="extract") && view.PublicCanCiteOrder==view.FamilyCanCiteOrder);
        var bad=Path.Combine(saveRoot,"dossier-"+id+".json");
        File.WriteAllText(bad,"{");
        try{storage.FileDecision(id,choice);Must(false);}catch(InvalidDataException){}
        Must(File.ReadAllText(bad)=="{");
    }
});
Test("四封场外来件只在送达后展示，重放既不重复计数也不泄露谈话",()=>{
    foreach(var (role,scene,key,when,title) in new[]{
        (Ilena,"foyer","split",At(1224,9),"候领处的长凳"),
        (Karla,"chalk","hours",At(1220,9),"一张明信片"),
        (Celestin,"noticeMap","wall",At(1228,12),"补登记窗口的路"),
        (Mathilde,"ribbon","marks",At(1231,18),"缎带的去处")})
    {
        var x=Seek(role,scene);var start=x.Capture();Must(x.View().Offstage);
        Choose(x,key);
        if(role==Celestin){Advance(x,"homecoming");Choose(x);}
        Must(x.AdvanceTo(when-1).Accepted && x.Active!.Minute==when-1,scene);
        Must(!x.View().Archive.Any(a=>a.Title==title || a.Record?.Scene==scene));
        if(role==Karla)Must(!x.LocalOpinion(role)[1].Note.Contains("夜校明信片"));
        x=WinterSession.Restore(pack,x.Capture());
        Must(x.AdvanceTo(when).Accepted && x.View().Archive.Count(a=>a.Title==title)==1,scene);
        if(role==Karla)
        {
            Must(x.LocalOpinion(role)[1].Note.Contains("夜校明信片"));
            var alt=WinterSession.Restore(pack,start);Choose(alt,"bread");Must(alt.AdvanceTo(when).Accepted);
            var a=x.LocalOpinion(role)[1];var b=alt.LocalOpinion(role)[1];
            Must(a.Note!=b.Note && a.Contacts==b.Contacts && Text(a.Currents)!=Text(b.Currents));
        }
        Run(x,role);
        var view=x.Read(role);
        Must(view.Reports.Single(z=>z.Annual).Details.Count(d=>d.Heading==title)==1);
        Must(!view.Archive.Any(a=>a.Record?.Scene==scene));
        Must(!Text(x.Read(Oswin)).Contains(title));
    }
});
Test("十月月评随真实交办验收，复查机关和履约状态不随重复阅读改变",()=>{
    foreach(var way in new[]{"deputy","self","skip"})
    {
        var s=New();Run(s,Oswin,new(){["yard"]=way,["reform"]="lab"});
        Must(s.Read(Oswin).Archive.Any(a=>a.Title=="第 22 席的约定" && a.Text.Contains("已提交")));
        Must(s.Start(Ilena).Accepted);Advance(s);Choose(s);Advance(s);Choose(s);
        Must(s.AdvanceTo(At(1031,23,59)).Accepted);
        Must(s.View().Caption.Contains(way=="deputy"?"御前  52":"御前  50"),s.View().Caption);
        Must(s.AdvanceTo(At(1101)).Accepted);
        var again=WinterSession.Restore(pack,s.Capture());
        Must(again.View().Caption.Contains(way=="deputy"?"御前  53":"御前  50"));
        Must(again.View().Reports.Last().Text.Contains("月评")==(way=="deputy"));
        Run(again,Ilena,new(){["response"]="refer"});
        var tile=again.Planning(Ilena)!.Tiles.Single(t=>t.Title=="部门复查");
        Must(tile.State=="已办" && tile.Sources.Length==0 && pack.Book.Briefs.ContainsKey(tile.Title));
        Must(again.Read(Ilena).Archive.All(a=>a.Record?.Scene!="refer"));
    }
});
Test("复盘分清二次退回、决胜否决和短款下仍有余钱",()=>{
    foreach(var settings in new[]{new Dictionary<string,string>{["seal"]="return",["reviewSeal"]="return"},
        new(){["vote"]="no"},new(){["agenda"]="budget",["seal2"]="return"}})
    {
        var s=New();Run(s,Oswin,settings);Run(s,Ilena);
        string scene=settings.Keys.Last();var advice=s.ReviewAid()!;
        Must(advice.ReturnTo==scene && s.Bookmarks(Oswin).Any(t=>t.Key==scene),advice.ReturnTo);
    }
    foreach(bool hold in new[]{true,false})
    {
        var s=New();Run(s,Oswin,new(){["vote"]="no"});Run(s,Ilena,hold?new(){["response"]="hold"}:null);
        var review=s.ReviewAid()!;
        Must(review is {Person:Oswin,ReturnTo:"vote"} && review.Days[^1] is {Grant:0,AtCity:0,Delivered:800} last &&
            last.Status.Contains("未签准") && !last.Status.Contains("收款") && (!hold || review.Conclusion.Contains("补登")),review.Conclusion);
    }
    var branch=New();Run(branch,Oswin,new(){["bank"]="full"});Run(branch,Ilena,new(){["travel"]="rush",["probe"]="books"});
    var line=branch.ReviewAid()!;
    Must(line.Days[^1].Remainder>=10 && line.Days[^1].Owed>0 && line.ReturnTo=="probe",line.Conclusion);
});
Test("五段封卷与共同回顾，月末落盘、跨进程读回",()=>{
    var s=New();
    Must(!s.Start(Ilena).Accepted);
    foreach(var r in Enum.GetValues<Role>())
    {
        Run(s,r,persist:true);
        var c=s.Capture().Finished[^1];
        Console.WriteLine($"{r} {c.Orders.Length} 操作，{c.Reports.Length} 报告。{s.LastEnding()}");
        Must(c.Reports.Count(t=>t.Annual)==1 && c.Reports.Any(t=>t.Heading.Contains("12 月")));
        s=storage.Load(storage.List("history-").First().Key);
        Must(s.IsDone(r));
    }
    Console.WriteLine(s.Chorus());
    Must(s.Complete && s.Chorus().Body.Contains("已领 1,000"),s.Chorus().Body);
    Must(storage.Seen().Distinct().Count()==5);
});
Test("逐日两簿互证，封卷后只读，另分支和后来提交的材料不倒改原账",()=>{
    var s=New();Must(s.ReviewAid()==null);
    Run(s,Oswin);Must(s.ReviewAid()==null);
    Run(s,Ilena,new(){["probe"]="books"});var raw=Text(s.Capture());
    var original=s.ReviewAid()!;var days=original.Days;
    Must(original.EndingId=="closed" && original.Street.Text.Contains("982"));
    Must(raw==Text(s.Capture()) && days.Length==32 && days[0].Minute==At(1201) && days[^1].Minute==At(10101));
    Must(days[9].AtCity==0 && days[10].AtCity==2000 && !days[17].Cargo && days[18].Cargo);
    Must(days.Take(25).All(d=>d.Extra==0 && d.Today==0 && d.Delivered==800));
    Must(days.Skip(25).All(d=>d.Today==26) && days[^1].Delivered==982 && original.ReturnTo=="probe");
    Must(s.Start(Karla).Accepted && s.ReviewAid()==null);
    Run(s,Karla);Run(s,Celestin);
    Must(Text(s.ReviewAid()!)==Text(original));
    Must(s.AdditionalMaterial()=="证词和委托");
    var supplement=s.Fork(WinterSaves.NewKey(),"补交","",Ilena,"response");
    Run(supplement,Ilena);Must(supplement.ReviewAid()!.EndingId=="witness");
    Must(supplement.AdditionalMaterial()=="" && supplement.ReviewAid()!.Days[^1].Delivered==1000);
    Must(Text(s.ReviewAid()!)==Text(original));
    var fork=s.Fork(WinterSaves.NewKey(),"另查","",original.Person,original.ReturnTo);
    Must(fork.ReviewAid()==null);Run(fork,Ilena,new(){["probe"]="field"});
    var alt=fork.ReviewAid()!;
    Must(alt.Days[^1].Delivered==1000 && Text(s.ReviewAid()!)==Text(original));
    foreach(var l in new[]{original,alt})
    {
        Must(l.Days.Sum(x=>x.Today)==l.Days[^1].Extra && l.Days.All(d=>d.AtCity==d.Distributed+d.Remainder &&
            d.Remainder>=0 && d.Distributed==10*d.Extra && 800+d.Extra==d.Delivered && d.Today>=0));
        Must(l.Days.Zip(l.Days.Skip(1)).All(p=>p.First.Delivered+p.Second.Today==p.Second.Delivered));
    }
});
Test("身份与旧视口，快进等待，不向御前泄露排班与赊销",()=>{
    var s=Seek(Oswin,"shift");
    Must(!s.Start(Karla).Accepted && !s.Play(true) && !s.Next().Accepted);
    string old=Text(s.Capture());
    Must(!s.Answer("shift","made-up").Accepted && !s.Answer("response","refer").Accepted && old==Text(s.Capture()));
    Choose(s,"focus"); Advance(s,"credit"); Choose(s);
    var t=Text(s.View());
    Must(!t.Contains("熟手") && !t.Contains("二十人没有") && !t.Contains("赊购"));
    Run(s,Oswin);
    Run(s,Karla);
    Must(Text(s.Read(Karla)).Contains("工日"));
    Must(!Text(s.Read(Oswin)).Contains("熟手"));
});
Test("十日倒计时中途手存，未知事实不泄露",()=>{
    var s=Seek(Ilena,"probe");
    Must(s.Planning(Ilena)!.Slots[1]=="可主持" && s.Planning(Ilena)!.Caption.Contains("指令尚余 7 日"));
    Choose(s);
    Must(s.AdvanceTo(At(1210,18,4)).Accepted);
    Must(!Text(s.View()).Contains("1,000 户") && !Text(s.View()).Contains("故意删户"));
    storage.Save("manual1",s.Capture());
    var read=storage.Load("manual1",99);
    Must(Text(read.View())==Text(s.View()));
    Must(s.AdvanceTo(At(1211)).Accepted && Text(s.View()).Contains("60 户"));
    Run(s,Ilena); Run(read,Ilena);
    Must(Text(s.LastEnding())==Text(read.LastEnding()));
});
Test("十二月初先取档后通知，迟报另附，回读不重结",()=>{
    var s=Seek(Oswin,"deal");
    Choose(s); Advance(s,"courier"); Choose(s); Advance(s,"vote"); Choose(s); Advance(s,"seal"); Choose(s);
    var t=s.Next(); var w=t.Months.Single();
    Must(w.Active!.Minute==At(1201) && w.Active.DeliveredReports+1==w.Active.Reports.Length);
    var fresh=WinterSession.Restore(pack,w);
    Must(!fresh.View().Reports.Any(r=>r.Heading.Contains("11 月")) && !Text(fresh.View()).Contains("十一月实际产出"));
    Must(fresh.Statistics(11)==null && fresh.Statistics() is {Month:10,Curve.Length:10});
    Advance(fresh,"letter");
    Must(Text(s.View())==Text(fresh.View()));
    Choose(s); Advance(s,"supplement"); Choose(s);
    Must(s.View().Reports.Count(r=>r.Addendum)==1);
    Must(s.View().Reports.Any(r=>r.Text.Contains("十八城")&&r.Text.Contains("100 万")));
    Must(s.View().Reports.Any(r=>r.Text.Contains("103 万")));
});
Test("一月两种国策次序，降档、读档与游说前后随机边界",()=>{
    var s=Seek(Oswin,"earlyBank",new(){["priority"]="bank"});
    Must(s.Active!.Minute==At(129)); Choose(s,"full");
    while(s.Active!.Pending!="downgrade"){if(s.Active.Pending!=null)Choose(s);Advance(s);}
    var start=s.Capture();
    Choose(s,"auto"); Must(!s.Answer("downgrade","assisted").Accepted);
    var v=WinterSession.Restore(pack,start); Choose(v,"keep");
    Run(v,Oswin); Run(s,Oswin);
    Must(!s.Capture().Finished[0].Knows("interest") && v.Capture().Finished[0].Knows("interest"));
    var deal=Seek(Oswin,"deal").Capture();
    var outcomes=new HashSet<bool>();
    for(ulong seed=1;seed<=16;seed++)
    {
        var x=WinterSession.Restore(pack,deal,seed);
        Choose(x,"talk");
        outcomes.Add(x.Active!.Orders[^1].Won);
        var y=WinterSession.Restore(pack,x.Capture(),seed+999);
        Advance(x);Advance(y);
        Must(x.Active.Pending==y.Active!.Pending);
    }
    Must(outcomes.Count==2);
});
Test("工地判定前可改，已判定后保持，城市与总览不能重复申请",()=>{
    var s=Seek(Oswin,"yard");Choose(s);var w=s.Capture();
    var paths=new HashSet<string>();
    for(ulong i=1;i<=24;i++)
    {
        var x=WinterSession.Restore(pack,w,i); Advance(x);
        paths.Add(x.Active!.Pending!);
        if(x.Active.Pending!="route")continue;
        var y=WinterSession.Restore(pack,x.Capture(),i+21);
        Must(y.Active!.Pending=="route" && !y.Answer("yard","deputy").Accepted);
        Choose(y,"stagger");Run(y,Oswin);
        Must(Text(y.Read(Oswin)).Contains("8,000"));
    }
    Must(paths.SetEquals(["route","coal"]));
});
Test("末票否决、失去预算、迟批与补发上限",()=>{
    foreach(var agenda in new[]{"relief","budget","extra"})
    foreach(var move in new[]{"yes","no","return","none"})
    {
        var s=New();
        var opts=new Dictionary<string,string>{{"agenda",agenda},{"deal",move=="none"?"none":"open"},
            {"vote",move=="no"?"no":"yes"},{"vote2",move=="no"?"no":"yes"},
            {"seal",move=="return"?"return":"sign"},{"seal2",move=="return"?"return":"sign"}};
        Run(s,Oswin,opts);Run(s,Ilena);
        bool funded=move=="yes" || move=="return" && agenda!="budget";
        Must(s.Read(Ilena).Cities[4].Comment.Contains("十一月原报") &&
            s.Read(Ilena).Cities[4].Comment.Contains(funded?"今日名册 1,000 户，实领 1,000 户":"今日名册 1,000 户，实领 800 户"));
        Must(s.LastEnding().Body.Contains(funded?"已领 1,000 户":"已领 800 户"),s.LastEnding().Body);
    }
});
Test("同样赶在补正前到款仍须保留不同收文日，未批准不作待汇",()=>{
    var draft=new OfficeInput(Days(10101),true,true,true,true,Days(1110),Days(1219),
        "erase","aid",true,"field","restore",false,false,false);
    var early=WinterOffice.Evaluate(draft);
    var late=WinterOffice.Evaluate(draft with{FundDay=Days(1210)});
    var declined=WinterOffice.Evaluate(draft with{FundDay=-1});
    Must(early.TransferDay==Days(1211) && late.TransferDay==Days(1212) && early.Delivered==late.Delivered &&
        declined.TransferDay==null && declined.Nodes.Any(n=>n.Contains("追加未签准")));
});
Test("地图把十一月的原报和当天核准、签领分开列示",()=>{
    var file=Seek(Ilena,"probe");
    Must(file.View().Cities[4].Comment.StartsWith("十一月原报") && !file.View().Cities[4].Comment.Contains("今日名册"));
    foreach(string id in new[]{"field","read","inside"}){Choose(file,id);Advance(file);}
    Choose(file,"restore");
    Must(file.View().Cities[4].Comment.Contains("今日名册 1,000 户，实领 800 户"),file.View().Cities[4].Comment);
});
Test("民生、案卷与财务权限互不串读",()=>{
    var s=New();
    Run(s,Oswin,new(){["deal"]="favor"});Run(s,Mathilde);Run(s,Ilena);
    Must(!Text(s.Read(Ilena)).Contains("便利"));
    Must(!Text(s.Read(Mathilde)).Contains("追加")&&!Text(s.Read(Mathilde)).Contains("核定"));
    Must(!s.CanStart(Mathilde));
    var copy=s.Fork(WinterSaves.NewKey(),"重访","另看供煤",Oswin,"coal");
    Advance(copy,"coal");Choose(copy,"wait");Run(copy,Oswin);
    Must(s.IsDone(Ilena) && s.IsDone(Mathilde) && copy.MustRevisit(Ilena) && copy.MustRevisit(Mathilde));
    Run(copy,Ilena); Run(copy,Mathilde); Must(s.Capture().Id!=copy.Capture().Id);
});

Test("后四人 24 种顺序，早到的材料生效，迟到的证词不倒改旧案",()=>{
    static IEnumerable<Role[]> Permute(Role[] group)
    {
        if(group.Length==0){yield return [];yield break;}
        foreach(var first in group)
            foreach(var rest in Permute(group.Where(x=>x!=first).ToArray()))
                yield return [first,..rest];
    }
    int total=0;
    var baseline=New();Run(baseline,Oswin);
    foreach(var order in Permute([Ilena,Karla,Celestin,Mathilde]))
    {
        var route=WinterSession.Restore(pack,baseline.Capture());
        string frozen="";
        foreach(var role in order)
        {
            Run(route,role,new(){["probe"]="books",["invitation"]="no",["afternoon"]="walk"});
            if(role==Ilena)
            {
                frozen=Text(route.Read(Ilena));
                var pre=order.TakeWhile(p=>p!=Ilena);
                bool extra=pre.Contains(Celestin)||pre.Contains(Karla);
                Must(route.LastEnding().Body.Contains(extra?"1,000 户，仍缺 0":"982 户，仍缺 18"),route.LastEnding().Body);
            }
            if(frozen!="")Must(frozen==Text(route.Read(Ilena)),"新材料改写了已封存的行政卷");
            route=WinterSession.Restore(pack,route.Capture(),(ulong)(total+10));
        }
        Must(route.Complete && route.Chorus().Body.Contains("碰了面"));
        string chorus=route.Chorus().Body;
        Must(chorus.Contains("公主原卷尚未采用")== (Array.IndexOf(order,Karla)>Array.IndexOf(order,Ilena)));
        Must(chorus.Contains("原卷未用这份委托")== (Array.IndexOf(order,Celestin)>Array.IndexOf(order,Ilena)));
        total++;
    }
    Must(total==24);
});
Test("月报算足月尾，收讫簿算足十二月的最后一日",()=>{
    var s=New();Run(s,Oswin,new(){["study"]="tools"});
    foreach(var (m,sum) in new[]{(5,"1,200"),(6,"2,400"),(7,"3,600")})
        Must(s.Read(Oswin).Reports.Single(r=>r.Heading.Contains($"年 {m} 月")).Text.Contains("累计 "+sum+" 洛朗"),m+" 月科研少算");
    Run(s,Ilena,new(){["expedite"]="no"});
    Must(s.LastEnding().Body.Contains("已领 996 户"),s.LastEnding().Body);
    Must(s.Read(Ilena).Reports.Last().Text.Contains("已领 996 户"));
    var t=s.Read(Oswin).Reports;
    Must(t[0].Text.Contains("累计上缴 0 洛朗") && t[1].Text.Contains("累计上缴 1,737,375 洛朗"),"新月款项不进上月原报");
    Must(Text(t[1].Details).Contains("截至本月中央实收地方上缴 1,737,375 洛朗") &&
        Text(t.Last().Details).Contains("本年累计中央实收地方上缴 6,949,500 洛朗"),"上缴不混作地方收入");
});
Test("实际到货日决定补发窗口，获批不足以领取",()=>{
    string Total(string coal,string route,string work)
    {
        var s=New();Run(s,Oswin,new(){["coal"]=coal,["route"]=route,["yard"]=work});
        Run(s,Ilena);
        return s.LastEnding().Body;
    }
    Must(Total("import","stagger","deputy").Contains("已领 1,000"));
    Must(Total("wait","reroute","deputy").Contains("已领 980"));
    Must(Total("wait","stagger","deputy").Contains("已领 944"));
    Must(Total("wait","stagger","skip").Contains("已领 872"));
});
Test("第二次御前决胜与重新签押各自待答，不能沿用第一次的决胜票",()=>{
    foreach(var action in new[]{"no","sign","return"})
    {
        var s=Seek(Oswin,"reviewVote",new(){["seal"]="return"});
        Must(s.Active!.Minute==At(1205) && s.View().Ballot==new RollCall(23,23,0));
        Choose(s,action=="no"?"no":"yes");
        if(action!="no")
        {
            Advance(s,"reviewSeal");
            Must(!s.View().Message.Contains("已签准"));
            Choose(s,action);
        }
        Run(s,Oswin);
        var read=s.Read(Oswin);
        Must(read.Caption.Contains(action=="return"?"威望  80":"威望  90"),read.Caption);
        Must(s.LastEnding().Body.Contains(action=="sign"?"12 月 5 日":"本冬") ||
            action=="return" && s.LastEnding().Body.Contains("重审前"),s.LastEnding().Body);
    }
});
Test("各篇信息与档案原文，口头咨询不向邻居取证",()=>{
    var s=New();Run(s,Oswin);Run(s,Celestin,new(){["retainer"]="oral",["directory"]="forms"});
    var c=s.Capture().Finished[^1];
    Must(!c.Knows("proof") && !c.Knows("file") && !c.Knows("consent") && c.Knows("directions") && c.Knows("alternate"));
    Must(!Text(s.Read(Oswin)).Contains("原来每人二十天"),"现场原文进入御前");
    var w=Seek(Celestin,"proof");
    Must(!Text(w.View()).Contains("申请人决定亲自递交"));
    var x=Seek(Ilena,"correction",new(){["agenda"]="budget"});
    string then=x.View().Scene!.Body;
    Choose(x);Run(x,Ilena);
    var record=x.Read(Ilena).Archive.Single(a=>a.Record?.Scene=="correction").Record!;
    Must(record.Text==then && record.Text.Contains("尚未收到追加款") && record.Text.Contains("市库还没见到钱"),record.Text);
    var s2=Seek(Oswin,"letter",new(){["seal"]="return"});
    Must(s2.View().Scene!.Body.Contains("十二月五日重审"));
    var early=Seek(Ilena,"correction");Must(early.View().Scene!.Body.Contains("这两叠都写着"));
    var denied=Seek(Ilena,"correction",new(){["vote"]="no"});
    Must(denied.View().Scene!.Body.Contains("市库还没见到钱"));
});
Test("改前篇后重算受影响的月报，待续点只能被更早失效点取代",()=>{
    var s=New();Run(s,Oswin);Run(s,Karla);Run(s,Ilena);Run(s,Celestin);Run(s,Mathilde);
    var frozen=Text(s.Capture());
    var a=s.Fork(WinterSaves.NewKey(),"不具名","",Karla,"release");
    Run(a,Karla,new(){["release"]="quiet"});
    Must(a.MustRevisit(Ilena) && a.Capture().Revisit.Single(x=>x.Role==Ilena).Minute==At(1225));
    var b=a.Fork(WinterSaves.NewKey(),"缓建","",Oswin,"yard");
    Run(b,Oswin,new(){["yard"]="skip"});
    var r=b.Capture().Revisit.Single(x=>x.Role==Ilena);
    Must(r.Minute==At(1101,8) && r.Reports.Count(t=>t.Text.Contains("仍按原有货站"))==2,Text(r));
    Must(b.IsDone(Celestin) && b.MustRevisit(Karla));
    Run(b,Ilena);Run(b,Mathilde);Run(b,Karla);
    Must(b.Complete && Text(s.Capture())==frozen);
});
Test("重玩冬运、周末续办和二次读档后，仍须核对原来约好的街口相遇",()=>{
    var s=New(); Run(s,Oswin);Run(s,Mathilde,new(){["invitation"]="no",["afternoon"]="walk"}); Run(s,Celestin);
    var original=s.Read(Celestin).Archive.Single(a=>a.Record?.Scene=="return").Record!;
    Must(original.Text.Contains("会在街口"));
    foreach(var after in new[]{"practice","walk"})
    {
        var fork=s.Fork(WinterSaves.NewKey(),"车票","",Oswin,"coal");
        Run(fork,Oswin,new(){["coal"]="wait"});
        Must(fork.MustRevisit(Mathilde) && fork.IsDone(Celestin));
        Must(fork.Start(Mathilde).Accepted);
        var resumed=WinterSession.Restore(pack,fork.Capture()); Run(resumed,Mathilde,new(){["invitation"]="no",["afternoon"]=after});
        Must(resumed.MustRevisit(Celestin)==(after=="practice"));
        if(after=="practice")
        {
            Must(resumed.Start(Celestin).Accepted);Advance(resumed,"return");
            Must(!resumed.View().Scene!.Body.Contains("会在街口"));
        }
    }
    Must(s.Read(Celestin).Archive.Single(a=>a.Record?.Scene=="return").Record==original);
});
Test("冬运改价只重写未购买的价签，周末不变，实付改变才回到当日上午",()=>{
    var s=New();Run(s,Oswin);Run(s,Mathilde,new(){["treat"]="home"});
    var old=s.Capture().Finished[^1];string frozen=Text(old);
    var a=s.Fork(WinterSaves.NewKey(),"物价变动","",Oswin,"coal");
    Run(a,Oswin,new(){["coal"]="wait"});
    Must(a.IsDone(Mathilde)&& !a.MustRevisit(Mathilde));
    var newer=WinterSession.Restore(pack,a.Capture()).Capture().Finished.Single(c=>c.Role==Mathilde);
    Must(newer.Reports==old.Reports && newer.FinalText==old.FinalText && Text(s.Capture().Finished[^1])==frozen);
    var changed=old.Orders.Zip(newer.Orders).Where(p=>p.First!=p.Second).Select(p=>p.Second).ToArray();
    Must(changed.Select(t=>t.Scene).SequenceEqual(new[]{"errand","treat"}) &&
        changed[0].Record!.Text.Contains("9.45 洛朗") && changed[1].Record!.Text.Contains("还剩 6 洛朗"));
    var b=a.Fork(WinterSaves.NewKey(),"换回煤运","",Oswin,"coal");
    Run(b,Oswin);Must(Text(b.Capture().Finished.Single(c=>c.Role==Mathilde))==frozen);
    var c=New();Run(c,Oswin);Run(c,Mathilde);
    var d=c.Fork(WinterSaves.NewKey(),"实付不同","",Oswin,"coal");Run(d,Oswin,new(){["coal"]="wait"});
    Must(d.MustRevisit(Mathilde) && d.Capture().Revisit.Single().Minute==At(1224,9));
});
Test("冬运按运力预估，回单到达后才给出确日，保留当时的判断",()=>{
    var t=Seek(Oswin,"panic",new(){["coal"]="wait"});
    Must(t.View().Scene!.Body.Contains("一日运力")&&t.View().Scene!.Body.Contains("% 至"));
    var work=t.Planning(Oswin)!.Tiles.Where(row=>row.State=="冻结").ToArray();
    Must(work.Length==2 && work[0].Detail.Contains("30 / 56 日") && work[1].Detail.Contains("15 / 70 日"));
    var s=Seek(Ilena,"prepare");
    var forecast=s.View().Scene!.Body;
    Must(forecast.Contains("车次和卸货能力")&&forecast.Contains("日至12 月"));
    Run(s,Ilena);
    var docs=s.Read(Ilena).Archive.Select(x=>x.Record).ToList();
    Must(docs.Single(x=>x?.Scene=="response")!.Text.Contains("冬货已于"));
    Must(docs.Single(x=>x?.Scene=="prepare")!.Text==forecast);
});
Test("两次周结算，一件裙子只付一次。账面没钱时舞课保留可行替代",()=>{
    var paid=Seek(Mathilde,"freeHour");
    var options=paid.View().Scene!.Choices;
    string balance=paid.View().Scene!.Body;
    Must(balance.Contains("新裙摆") && !options[0].Allowed && options[1].Allowed,balance);
    Must(!paid.Answer("freeHour","lesson").Accepted);
    Choose(paid,"teach");Run(paid,Mathilde);
    var savings=Seek(Mathilde,"freeHour",new(){["errand"]="records",["treat"]="home"});
    Must(!savings.Active!.Knows("shop") && savings.View().Scene!.Body.Contains("还剩 16 洛朗"));
    Choose(savings,"lesson");Run(savings,Mathilde);
    var c=savings.Capture().Finished[^1];
    Must(c.Reports.All(x=>x.Text.Contains("11 洛朗")) && savings.LastEnding().Body.Contains("花掉 7"));
    var atHome=Seek(Mathilde,"weekbook",new(){["errand"]="mend",["treat"]="home"});
    Must(!atHome.Active!.Knows("records")&&!atHome.Active.Knows("shop") && atHome.View().Scene!.Body.Contains("还剩 18 洛朗"));
});
Test("只改赊欠不清空工班、证词与行政答复",()=>{
    var s=New();Run(s,Oswin,new(){["shift"]="focus"});Run(s,Karla);Run(s,Ilena);Run(s,Celestin);Run(s,Mathilde);
    var fork=s.Fork(WinterSaves.NewKey(),"只改赊欠","",Oswin,"shift");
    Run(fork,Oswin,new(){["shift"]="focus",["credit"]="no"});
    Must(fork.Complete && fork.Capture().Revisit.Length==0,"相容经历被误清");
    Must(s.Chorus().Body.Contains("商铺实收 2,320 洛朗，已赊 80 洛朗。此后仍缺 0 洛朗")&&
        fork.Chorus().Body.Contains("没有新记赊欠。此后仍缺 80 洛朗"),s.Chorus().Body);
    var altered=s.Fork(WinterSaves.NewKey(),"改排班","",Oswin,"shift");Run(altered,Oswin);
    Must(altered.MustRevisit(Karla) && altered.MustRevisit(Ilena) && altered.IsDone(Mathilde));
});
Test("逐月、逐日、一次推进在所有可见决定与原报上一致",()=>{
    var basic=New();Run(basic,Oswin);
    var variant=New();Must(variant.Start(Oswin).Accepted);
    for(int i=0;i<800 && variant.Active is {} c;i++)
    {
        if(c.Pending==null)Must(variant.AdvanceTo(c.Minute+Day).Accepted);
        else Choose(variant);
    }
    Must(variant.IsDone(Oswin) && Text(basic.Read(Oswin))==Text(variant.Read(Oswin)));
});
Test("只允许御前在十月拟稿，草稿随档恢复，核定须经配套与生效",()=>{
    var s=Seek(Oswin,"tax");
    Must(s.Fiscal(true) is {Final:false,CanChange:true});
    Must(!s.Amend("old",1)&&!s.Amend("a",16)&&s.Amend("b",4));
    var d=s.Fiscal()!;
    Must(d.Data.Cities.Length==20 && d.Data.Gap==22200 && d.Data.BudgetGap==0);
    storage.Save("manual3",s.Capture());
    var draft=storage.Load("manual3");
    Must(Text(draft.Fiscal()!)==Text(d));
    foreach(var support in new[]{"pause","solo","joint"})
    {
        var x=WinterSession.Restore(pack,draft.Capture());
        Choose(x,"b");Must(!x.Amend("a",2));
        Advance(x,"taxSupport");Choose(x,support);Advance(x,"taxVote");
        var status=x.View().Scene!.Body;
        Must(status.Contains(support=="joint"?"27 票":support=="pause"?"补件":"22 票"),status);
        Choose(x);Run(x,Oswin);
        var closing=x.Fiscal(true)!;
        Must(closing.Final && closing.Changes==4 && closing.Data.Applied==
            (support=="joint"?closing.Data.Proposed:closing.Data.Old));
        if(support!="joint")
        {
            Must(closing.Unadopted!=null && closing.Unadopted.Proposed!=closing.Data.Applied &&
                closing.Data.Proposed==7191500 && closing.Data.Cities[4].Applied==100000 &&
                closing.Data.Postal==0 && closing.Data.Local==0 && closing.Data.Gap==0 &&
                closing.Data.Cities.All(row=>row.Keep==row.Revenue-row.Applied && row.Local==0));
        }
        else
        {
            Must(closing.Unadopted==null);
            Must(x.Ballots().Any(r=>r.Id=="tax" && r.Version=="乙案·修04"));
            Must(x.Ballots().Any(r=>r.Title=="1029 年度预算" && r.Version.Contains("乙案·修04")));
            storage.Save("taxrev",x.Capture());var reloaded=storage.Load("taxrev");
            Must(Text(x.Ballots())==Text(reloaded.Ballots()));
            Must(reloaded.Fiscal(true)!.Terms.Contains("已生效"));
        }
        Must(x.Start(Ilena).Accepted && x.Fiscal()==null);
    }
});
Test("试算退回、存取与交卷按同一稿报价。节煤后铁路可按期送煤",()=>{
    var s=Seek(Oswin,"tax");
    foreach(var plan in new[]{"a","b"})
    for(int revision=1;revision<=15;revision++)
    {
        Must(s.Amend(plan,revision));
        var sheet=s.Fiscal()!.Data;
        var view=s.View();
        static string Money(decimal d)=>d.ToString("#,##0.##",System.Globalization.CultureInfo.InvariantCulture)+" 洛朗";
        Must(view.Sections.Single(p=>p.Id=="money").Lines.Single(l=>l.Title=="地方上缴").Text.Contains(Money(sheet.Proposed)));
        Must(view.Cities.Zip(sheet.Cities).All(t=>t.First.Name==t.Second.Name && t.First.Comment.Contains("拟缴 "+Money(t.Second.Proposed))));
        Must(!view.Sections.Any(p=>p.Lines.Any(l=>l.Title=="草案的民生承诺")));
        var quote=sheet.Proposed/10000m;
        var before=s.View().Scene!.Choices.Single(a=>a.Id==plan).Detail;
        Must(before.Contains($"修订稿 {quote:0.####} 万"));
        var copy=WinterSession.Restore(pack,s.Capture());
        Choose(copy,plan);
        var paper=copy.View().Archive.Single(r=>r.Record?.Scene=="tax").Record!;
        Must(paper.Receipt.Contains($"{quote:0.####} 万"),paper.Receipt);
    }
    foreach(var study in new[]{"heat","audit","tools"})
    {
        var c=Seek(Oswin,"coal",new(){["study"]=study});
        var items=c.View().Scene!.Choices;
        Must(items.Single(x=>x.Id=="rail").Detail.Contains(study=="heat"?"不误期":"3 日"));
        var note=items.Single(x=>x.Id=="wait").Detail;
        Must(note.Contains(study=="heat"?"6 日":"9 日"));
        Must(note.Contains("余热节煤")==(study=="heat") && note.Contains("接管国策")==(study!="heat"));
        Choose(c,"wait");
        Advance(c);if(c.Active!.Pending=="downgrade"){Choose(c);Advance(c);}
        Must((c.Active!.Pending=="panic")==(study!="heat"));
    }
});
Test("覆盖试演包每个场景与每个可选答复，未获准选择保持原状",()=>{
    int disallowed=0;
    void Explore(WinterSession s,Role who,Dictionary<string,string> path)
    {
        Must(s.Start(who).Accepted);
        while(s.Active!=null)
        {
            Advance(s);
            var start=s.Capture();var scene=s.View().Scene!;
            foreach(var c in scene.Choices)
            {
                var trial=WinterSession.Restore(pack,start);
                if(c.Allowed)
                {
                    Must(trial.Answer(scene.Id,c.Id).Accepted,$"{scene.Id} {c.Id} 应能回答");
                    allReplies.Add(scene.Id+"/"+c.Id);
                    WinterSession.Restore(pack,trial.Capture());
                }
                else
                {
                    Must(!trial.Answer(scene.Id,c.Id).Accepted && trial.Capture()==start && c.Reason.Length>0);
                    disallowed++;
                }
            }
            Choose(s,path.GetValueOrDefault(scene.Id));
        }
    }
    Dictionary<string,string>[] states=[
        new(),
        new(){["priority"]="bank",["earlyBank"]="full",["coal"]="wait",["agenda"]="budget",["visit"]="mill",
            ["expedite"]="no",["probe"]="books",["response"]="refer",["retainer"]="oral",["errand"]="records"},
        new(){["bank"]="full",["seal"]="return",["response"]="refer",["consent"]="withdraw",["invitation"]="no",["errand"]="mend"},
        new(){["bank"]="assisted",["yard"]="skip",["tax"]="a",["taxSupport"]="solo",["agenda"]="extra",
            ["deal"]="talk",["response"]="hold",["retainer"]="signed"}
    ];
    foreach(var route in states)
    {
        var s=New();foreach(var role in Enum.GetValues<Role>())Explore(s,role,route);
    }
    string[] missed=pack.Book.Scenes.SelectMany(e=>e.Choices.Select(c=>e.Id+"/"+c.Id)).Except(allReplies).ToArray();
    Must(missed.Length==0,string.Join(" ",missed));
    Must(disallowed>0 && allScenes.Count==pack.Book.Scenes.Length);
});
Test("损坏的续玩档不会封住好档，恢复时保留坏文件、上份备份和本机目录",()=>{
    string folder=Path.Combine(saveRoot,"isolated");
    var files=new WinterSaves(folder,pack);
    var session=New();
    Must(session.Start(Oswin).Accepted);
    Advance(session,"decree");
    files.Save("resume",session.Capture());
    Choose(session);
    files.Save("resume",session.Capture());
    files.Save("manual1",session.Capture());
    string damaged=Path.Combine(folder,"resume.json");
    File.WriteAllText(damaged,"未写完");
    var pristine=files.Load("manual1");
    Must(!files.PreserveResume());
    Must(files.Load(files.List("held").Single().Key).Active?.Pending=="decree");
    files.Save("resume",pristine.Capture());
    Must(files.Load("resume").Active?.Pending==null && files.Load("resume",backup:true).Active?.Pending=="decree");
    Must(File.ReadAllText(Directory.GetFiles(folder,"*.damaged").Single())=="未写完");
    var alone=new WinterSaves(Path.Combine(folder,"no-backup"),pack);
    alone.Save("resume",session.Capture());
    File.WriteAllText(Path.Combine(folder,"no-backup","resume.json"),"{}");
    Must(!alone.PreserveResume());
    alone.Save("resume",pristine.Capture());
    Must(alone.Load("resume").Active?.Orders.Length==1 && Directory.GetFiles(Path.Combine(folder,"no-backup"),"*.damaged").Length==1);
    Run(session,Oswin);
    files.Milestone(session.Capture());
    File.WriteAllText(Path.Combine(folder,"seen.json"),"{");
    File.WriteAllText(Path.Combine(folder,"history-.draft.json"),"x");
    Must(files.Seen().Single()==session.Capture().Finished.Single().FinalTitle);
    Run(session,Karla);
    files.Milestone(session.Capture());
    Must(files.Seen().Length==2 && Directory.GetFiles(folder,"*.damaged").Length==2);
});
Test("放弃新篇、重玩、续办，各自回到原状。无效节点与损坏的普通档使用独立备份",()=>{
    var s=New();Run(s,Oswin);Run(s,Karla);Run(s,Ilena);
    Must(s.Start(Mathilde).Accepted);
    Advance(s);Choose(s);Advance(s);
    var clean=WinterSession.Restore(pack,s.WithoutAttempt());
    Must(clean.CanStart(Mathilde)&&clean.IsDone(Karla));
    var f=clean.Fork(WinterSaves.NewKey(),"从转交处","",Karla,"release");
    Advance(f);
    var prior=WinterSession.Restore(pack,f.WithoutAttempt());
    Must(prior.IsDone(Karla)&&prior.IsDone(Ilena));
    Run(f,Karla,new(){["release"]="quiet"});
    Must(f.MustRevisit(Ilena) && f.Start(Ilena).Accepted);
    Advance(f,"response");Choose(f);
    var retry=WinterSession.Restore(pack,f.WithoutAttempt());
    Must(retry.MustRevisit(Ilena) && retry.Start(Ilena).Accepted);Advance(retry,"response");
    storage.Save("sample",s.Capture());storage.Save("sample",retry.Capture());
    File.WriteAllText(Path.Combine(saveRoot,"sample.json"),"{");
    try{storage.Load("sample");throw new Exception("损坏文件不得当作有效记录");}catch(InvalidDataException){}
    Must(storage.Load("sample",backup:true).Active!.Pending=="errand");
    var live=retry.Active!;
    foreach(var invalid in new[]{live with { Reports=[] },live with { Orders=live.Orders.RemoveAt(0) },
        live with{Index=-1},live with { DraftRevision=19 },live with { Minute=live.Minute-1 }})
    {
        try{WinterSession.Restore(pack,retry.Capture() with{Active=invalid});throw new Exception("没有阻止损坏记录");}
        catch(InvalidDataException){}
    }
    var first=New();
    for(int i=0;i<41;i++)storage.Save("unit-"+i,first.Capture());
    Must(storage.List("unit-").Count()==41 && storage.List("unit-",1).Count()==1);
});
Test("同为否决，若从十一月改到十二月，不得把新历史中的十一月原报写成已经否决",()=>{
    var s=New();Run(s,Oswin,new(){["agenda"]="relief",["deal"]="none"});Run(s,Ilena);
    string prior=Text(s.Read(Ilena));
    Must(prior.Contains("已遭否决"));
    var fork=s.Fork(WinterSaves.NewKey(),"改期","",Oswin,"agenda");
    Run(fork,Oswin,new(){["agenda"]="budget",["deal"]="none"});
    Must(fork.MustRevisit(Ilena) && fork.Start(Ilena).Accepted);
    Advance(fork,"plan");var report=fork.View().Reports.Last();
    Must(report.Text.Contains("仍在议程") && !report.Text.Contains("遭否决"),report.Text);
    Must(fork.View().Scene!.Body.Contains("仍在议程"));
    Run(fork,Ilena);
    Must(fork.LastEnding().Body.Contains("已领 800 户") && prior==Text(s.Read(Ilena)));
});
Test("两次另开分支仍回到最早受影响的环节。新利率只令急递借款重新签认",()=>{
    var x=New();Run(x,Oswin,new(){["deal"]="none"});Run(x,Karla);Run(x,Ilena);
    var y=x.Fork(WinterSaves.NewKey(),"撤回","",Karla,"release");
    Run(y,Karla,new(){["release"]="quiet"});
    Must(y.MustRevisit(Ilena));
    var z=y.Fork(WinterSaves.NewKey(),"改期","",Oswin,"agenda");
    Run(z,Oswin,new(){["agenda"]="budget",["deal"]="none"});
    Must(z.MustRevisit(Ilena) && z.Start(Ilena).Accepted);Advance(z,"plan");
    foreach(string mode in new[]{"post","skip","loan"})
    {
        var s=New();Run(s,Oswin,new(){["bank"]="full",["interest"]="ease"});Run(s,Ilena,new(){["travel"]=mode});
        var t=s.Fork(WinterSaves.NewKey(),"变更短借","",Oswin,"interest");Run(t,Oswin,new(){["interest"]="hold"});
        Must(t.MustRevisit(Ilena)==(mode=="loan"));
        if(mode=="loan")
        {
            Must(t.Start(Ilena).Accepted);Advance(t,"travel");Must(t.View().Scene!.Body.Contains("年率 4%"));
        }
        else
        {
            static string Quote(WinterSession game)=>game.Read(Ilena).Archive.Single(r=>r.Record?.Scene=="travel").Record!.Text;
            Must(Quote(s).Contains("年率 3.5%") && Quote(t).Contains("年率 4%"));
            Must(s.Read(Ilena).Reports.SequenceEqual(t.Read(Ilena).Reports));
        }
    }
});
Test("调查资料、原报、补报、实时曲线、年报五处同源，未送达不能跨篇读取",()=>{
    var x=Seek(Oswin,"supplement");
    var original=x.Statistics(11)!;
    Must(original.Missing==2 && original.Real==1_000_000m && x.Statistics(12)==null && x.Statistics(0)==null);
    string saved=Text(x.View().Reports);
    Choose(x);var latest=x.Statistics(11)!;
    Must(latest.Missing==0 && latest.Real==1_030_000m && latest.Corrected && x.Statistics(11,true)!.Missing==2);
    Must(saved==Text(x.View().Reports.Where(r=>!r.Addendum)),"原报被覆盖");
    Run(x,Oswin);
    var yearly=x.Statistics(0)!;
    Must(yearly.Curve.Sum(m=>m.Real)==yearly.Real &&
        yearly.Real-x.Statistics(0,true)!.Real==30_000m && yearly.Curve[10].Real==latest.Real &&
        x.Read(Oswin).Reports.Single(r=>r.Annual).Text.Contains((yearly.Real/10000).ToString("#,##0.##")));
    Must(x.Start(Karla).Accepted&&x.Statistics()==null);
});
Test("两条政治提前结局可从签令前分出亲办与代办历史，原结局仍然封存",()=>{
    string[][] cases=[["found","one","confirm"],["plan","one","confirm"],["ban","confirm","arrest","local","finish"],
        ["found","debate","sign","one","confirm"],["other","loss","accept","ban","confirm","free","chair","finish"]];
    foreach(var path in cases)
    {
        var system=WinterJunction.Continue(path,true);
        var player=WinterJunction.Continue(path,false);
        Must(system.Original.Closed && system.Original.Choices.Length==0 && system.Before.SequenceEqual(player.Continued));
        Must(!system.Record.Main && !system.Record.ByPlayer && system.Record.Complete && player.Record.ByPlayer);
        Must(system.Next.Route=="open" && system.Next.Detail.Contains("已经签署"),system.Next.Detail);
        Must(player.Next.Choices.Any(c=>c.Id=="cancel") && !player.Next.Closed);
        Must(system.Continued.Count(c=>c=="sign")==1 && !system.Continued.Contains("confirm"));
    }
});
Test("同月备卷、拒绝、暂缓、批准、仅讨论和代签，限期只有答应后起算",()=>{
    foreach(var original in new[]{"open","no","later","yes"})
    foreach(var request in new[]{"send","stay"})
    {
        var x=Seek(Ilena,"petition",new(){["courier"]=original});
        var root=Text(x.Capture().Finished);
        Must(x.Dispatch() is {Accepted:false,CanOrder:false,Signed:null});
        Choose(x,request);x.AdvanceTo(At(1106,9,59));
        Must(x.Dispatch()!.Signed==null);
        x.AdvanceTo(At(1106,10));Must((x.Dispatch()!.Signed!=null)==(original=="yes"));
        x.AdvanceTo(At(1112,9,59));Must(!x.Dispatch()!.ByProxy);
        x.AdvanceTo(At(1112,10));var order=x.Dispatch()!;
        bool delegated=original=="open" && request=="send";
        bool valid=original=="yes" || delegated;
        Must(order.ByProxy==delegated && order.CanOrder==valid && order.Paid==null && order.Accepted==(request=="send"));
        Advance(x,"travel");Must(x.View().Scene!.Choices[0].Allowed==valid);
        if(!valid)Must(!x.Answer("travel","rush").Accepted);
        Choose(x);x.AdvanceTo(At(1117,23,59));Must(x.Dispatch()!.Paid==null);
        x.AdvanceTo(At(1118));Must((x.Dispatch()!.Paid!=null)==valid);
        x.AdvanceTo(At(1118,9));var done=x.Dispatch()!;
        Must(request=="send"?done.Result==(valid?Nolan.Core.Decisions.DecisionOutcome.Success:
            Nolan.Core.Decisions.DecisionOutcome.Failure):done.Result==null);
        if(!valid)
        {
            var tiles=x.Planning(Ilena)!.Tiles;
            Must(tiles.Single(t=>t.Title=="誊本交接").State=="未开");
            if(request=="send")Must(tiles.Single(t=>t.Title=="限期调卷").State=="逾期");
        }
        Must(Text(x.Capture().Finished)==root && x.Ledger()==null);
        Run(x,Ilena);var money=x.Ledger()!;
        Must(money.Fare==(valid?239:0) && money.Transfer==2000 && money.Opening+money.Debt-money.Paid==money.Cash);
    }
});
Test("自动誊写隔日重查，四班封顶；普通递送、急递、授信与实领逐户勾稽",()=>{
    foreach(var method in new[]{"auto","assisted","full"})
    foreach(var fare in new[]{"post","rush","loan"})
    {
        if(method=="auto"&&fare=="loan")continue;
        var x=Seek(Ilena,"copies",new(){["bank"]=method,["travel"]=fare,["interest"]="ease"});
        Choose(x,"repeat");
        int first=At(fare=="post"?1120:1119,9);
        x.AdvanceTo(first);Must(x.Dispatch() is {Started:1,Copies:0});
        x.AdvanceTo(first+Day);Must(x.Dispatch() is {Started:1,Copies:1});
        x.AdvanceTo(first+2*Day);Must(x.Dispatch() is {Started:2,Copies:1});
        var reload=WinterSession.Restore(pack,x.Capture());
        reload.AdvanceTo(At(1130));Must(reload.Dispatch() is {Started:4,Copies:4,Clerks:1,NextShift:null});
        Run(reload,Ilena,new(){["probe"]="books"});
        var money=reload.Ledger()!;
        bool due=fare=="rush" && method!="auto";
        var review=reload.ReviewAid()!;
        Must(review.Days[^1].Remainder==(due?9:0) && review.Days[^1].Owed==money.Due);
        if(due)Must(review.Conclusion.Contains("中央尚欠 1 洛朗") && review.ReturnTo=="travel");
        Must(money.Transfer==(due?1999:2000) && money.Due==(due?1:0) && money.NewLoan==(fare!="post"&&!due?1:0));
        Must(money.Rate==(method=="full"?3.5m:4m) && money.TransferDay==Days(1211));
        Must(money.LocalWorks==10000m && money.CentralWorks==20000m && money.Research==3600m);
        Must(reload.LastEnding().Body.Contains(due?"已领 999 户":"已领 1,000 户"),reload.LastEnding().Body);
        Must(reload.Read(Ilena).Reports.Single(r=>r.Annual).Text.Contains(due?"1,990":"2,000"));
        Must(money.Paid==money.Research+money.CentralWorks+money.Transfer+money.Fare);
        Must(money.Entries.Count(p=>p.Id=="relief")==1 && money.MerchantDebt==20000);
        var month=reload.Read(Ilena).Reports.Single(a=>a.Heading.Contains("年 12 月"));
        Must(month.Details.Single(d=>d.Author=="财政部").Text.Contains(due?"市库留款 9 洛朗":"市库留款 0 洛朗"));
        Must(month.Details.Single(d=>d.Author=="社会事务部").Text.Contains(due?"已领 999":"已领 1,000"));
        storage.Save("manual2",reload.Capture());
        Must(Text(storage.Load("manual2").Read(Ilena).Reports)==Text(reload.Read(Ilena).Reports));
    }
});
Test("二十城、灰色居民、选区审批、跨城回信和当事人授权彼此分开",()=>{
    var s=Seek(Karla,"argument");
    Must(s.LocalOpinion(Oswin).Length==0);
    Choose(s,"time");Advance(s,"print");Choose(s,"issue");
    s.AdvanceTo(At(1113,23,59));Must(!s.LocalOpinion(Karla)[1].Note.Contains("工时"));
    s.AdvanceTo(At(1114));Must(s.LocalOpinion(Karla)[1].Note.Contains("工时"));
    Run(s,Karla,new(){["network"]="meeting"});
    var snapshot=Text(s.Capture());
    var read=s.LocalOpinion(Karla);
    Must(read.Length==20 && read.All(c=>c.Currents.Length==10 && c.Currents.Sum(x=>x.Percent)==100));
    Must(read[4].Copies==320 && read[4].Contacts==20 && read[1].Contacts==0 &&
        read[4].Loyalty==null && read[4].Note.Contains("仅交核查组"));
    var other=s.LocalOpinion(Oswin)[4];
    Must(other.Loyalty.HasValue && other.Contacts==null && !other.Note.Contains("核查组"));
    Must(s.LocalOpinion(Oswin,"official")[4].Election.Contains("3/4"));
    Must(s.LocalOpinion(Oswin,"expanded")[4].Election.Contains("1/4"));
    Must(Text(s.Capture())==snapshot);
});
Test("春季来信按时展开，两处次槽在正午完成。表决、施行、当届资格分开",()=>{
    var c=Seek(Oswin,"earlyBank",new(){["priority"]="bank"});
    Choose(c,"auto");
    PlanTile Node(string name)=>c.Planning(Oswin)!.Tiles.Single(t=>t.Title==name);
    Must(c.Planning(Ilena)==null && c.AdvanceTo(At(215,11,59)).Accepted);
    Must(Node("成立工务部").State=="首槽",Text(Node("成立工务部")));
    Must(c.AdvanceTo(At(215,12)).Accepted && Node("成立工务部").State=="已成");
    Advance(c,"reform");Choose(c,"watch");c.AdvanceTo(At(305,8,59));
    Must(!Text(c.Planning(Oswin)!).Contains("选举权改革") && !Text(c.View()).Contains("已收到选举权提议"));
    Advance(c,"franchise");Must(Node("选举权改革").Current);Choose(c,"propose");
    Must(Node("选举权改革").Paper?.Title=="他们能选谁" && c.Ballots().Length==0);
    c.AdvanceTo(At(408,11,59));Must(Node("开办研究院").State=="首槽");
    c.AdvanceTo(At(408,12));Must(Node("开办研究院").State=="已成");
    c.AdvanceTo(At(410));var vote=c.Ballots().Single();
    Must(vote.Id=="franchise" && vote.Seats.Count(t=>t.Vote=="赞成")==27 && vote.Seats.Count(t=>t.Vote=="反对")==19);
    Must(Node("选举权改革").State=="待行");
    Run(c,Oswin);Must(Node("选举权改革").State=="生效" && Node("选举权改革").Detail.Contains("1032"));
    Must(c.Start(Ilena).Accepted && c.Ballots().Length==0 && c.Planning(Oswin)==null);
});
Test("工日、亲眼目击、转交许可、送达时间与原始案情分别核对",()=>{
    foreach(int origin in new[]{0,1,2})
    foreach(string scope in new[]{"hours","ask"})
    foreach(string consent in new[]{"sign","quiet"})
    {
        var c=New(2,origin);
        Run(c,Oswin);Run(c,Karla,new(){["testimony"]=scope,["release"]=consent});
        Must(c.Start(Ilena).Accepted);
        while(c.Active!.Minute<At(1211))
        {
            Advance(c);Choose(c);
        }
        c.AdvanceTo(At(1212,17,59));Must(!Text(c.View()).Contains("改册目击证词"));
        c.AdvanceTo(At(1212,18));Must(Text(c.View()).Contains("工人证词")== (consent=="sign"));
        Run(c,Ilena,new(){["response"]="refer"});
        bool proven=scope=="ask" && consent=="sign" && origin==2;
        Must(c.LastEnding().Body.Contains("故意删户")==proven,c.LastEnding().Body);
        Must(c.LastEnding().Body.Contains("目击证词")==proven,c.LastEnding().Body);
        Must(!Text(c.Read(Oswin)).Contains("目击证词"));
    }
});
Test("二十城连续季度的收入分布与过劳能让同一国策的徽记静默更名与恢复",()=>{
    var first=WinterProsperity.Observe("rush");
    var second=WinterProsperity.Observe("rush","rush");
    Must(first.Cities==20 && first.Population>1000000 && first.Current=="黄金年代");
    Must(second.Current=="镀金的时代" && first.Id==second.Id && second.Data.Last().Growth==.05m);
    foreach(var third in new[]{"more","slow","gap"})
        Must(WinterProsperity.Observe("rush",third,"rush").Current=="黄金年代");
    Must(WinterProsperity.Observe("rush","rush","more").Current==second.Current);
    Must(WinterProsperity.Observe("rush","rush","more","more").Current==first.Current);
});
Test("相容历史与通关、代办、主线分别核对",()=>{
    static Attainment[] Cast(string id)=>Enum.GetValues<Role>().Select(r=>new Attainment(r,id,true,true,true,true)).ToArray();
    var five=Cast("A");
    Must(HistoryRules.Assess("A",five) is {TrueEnding:true,Common:true,Segments:5});
    var delegated=HistoryRules.Oswin("A",OswinOutcome.Delegated);
    foreach(var result in new[]{OswinOutcome.Banned,OswinOutcome.OneParty,OswinOutcome.Ordinary,OswinOutcome.Delegated})
    {
        var r=HistoryRules.Oswin("A",result);
        Must(HistoryRules.Assess("A",five.Skip(1).Append(r)) is {Others:true,Common:true,TrueEnding:false});
    }
    Must(HistoryRules.Assess("A",five.Skip(1).Append(delegated with {Main=true})).TrueEnding==false);
    Must(HistoryRules.Assess("A",five.Skip(1).Append(HistoryRules.Oswin("A",OswinOutcome.Abdicated))).TrueEnding);
    Must(!HistoryRules.Assess("A",five.Take(4).Append(five[4] with {Compatible=false})).Common);
    Must(!HistoryRules.Assess("A",five.Take(3).Concat(Cast("B").Skip(3))).Common);
    Must(!HistoryRules.Assess("A",five.Skip(1)).Others);
});
Test("同月筹备、正式批准、付款、建成和原有决定的硬边界",()=>{
    var grant=At(608);
    var file=new HistoryRules.Authority(HistoryRules.Resolution.Approved,At(601),At(628),null,null);
    Must(!HistoryRules.Inspect(file,grant-1,grant).Prepare);
    Must(HistoryRules.Inspect(file,grant,grant) is {Prepare:true,ProxyMayDecide:false,Pay:false,Enjoy:false});
    Must(HistoryRules.Inspect(file,At(628),grant) is {Pay:true,Enjoy:false});
    var built=file with{PaidAt=At(701),OpenedAt=At(815)};
    Must(!HistoryRules.Inspect(built,At(701),grant).Pay && !HistoryRules.Inspect(built,At(815)-1,grant).Enjoy);
    Must(HistoryRules.Inspect(built,At(815),grant).Enjoy);
    foreach(var verdict in Enum.GetValues<HistoryRules.Resolution>())
        Must(HistoryRules.Inspect(file with {Decision=verdict},grant,grant).ProxyMayDecide==
            (verdict is HistoryRules.Resolution.Discussed or HistoryRules.Resolution.Unseen));
});
Test("演练档在第三问前后重启，草案、日耗、待答与旧备份分别恢复",()=>{
    string[] a="draft start nominate advance executive advance".Split(' ');
    string[] b=[..a,"confirm"];
    storage.SaveExercise("chancellor",1,a);
    storage.SaveExercise("chancellor",2,b);
    var reloaded=new WinterSaves(saveRoot,pack);
    ChancellorProgress Read(int slot,bool backup=false)=>WinterOffice.Chancellor(reloaded.LoadExercise("chancellor",slot,backup)).Progress!;
    Must(Read(1) is {Question:3,Answered:2,ActiveSlots:1,DailyCosts:.80m} && Read(2) is {Question:0,Answered:3,ActiveSlots:1,DailyCosts:.80m});
    reloaded.SaveExercise("chancellor",1,b);
    Must(Read(1,true).Question==3 && Read(1).Answered==3);
    bool bad=false;
    try{storage.SaveExercise("chancellor",2,[..a,"nominate"]);}catch(ArgumentException){bad=true;}
    Must(bad && Read(2).Answered==3 && !reloaded.HasExercise("mandate",1));
});
Test("公职名册、维廷根推举与中央登记",CivilPollChecks.Run);
Test("交接另案只读、主次进度和远景原样留存，合卷与个人篇分开",()=>{
    var s=New();
    Must(s.Farewell()==null);
    Must(pack.Book.Afterword.Any(p=>p.Text.Contains("结婚吗")) && !pack.Book.Scenes.Any(p=>p.Text.Contains("结婚吗")));
    Run(s,Oswin);
    var snapshot=s.Capture();
    var plan=s.Planning(Oswin)!;
    var ending=s.Farewell()!;
    Must(ending is {CanGovern:false,Succeeded:true,PrimaryDays:10,SecondaryDays:5} &&
        ending.On==new DateOnly(1036,12,12) && s.Capture()==snapshot && !s.Complete);
    var file=new HearingPath(new(Mandate:2),Oswin).Prepare(false,true);
    while(file.Phase<14)file=file.CanSign?file.Sign("house"):file.Step();
    var open=file;
    foreach(string id in "permit transfer investigate publish propose vote defer".Split(' '))open=open.Act(id);
    var lost=s.Farewell(course:open.Succession())!;
    Must(lost.SecondaryDays==0 && lost.Succession.Consequence.Contains("听证前") && lost.Succession.LostEarlier &&
        lost.Archive.Tiles.Single(t=>t.Title=="沿线储备").State=="停用");
    foreach(string id in "seal sign first second accord list finish preserve transfer investigate publish propose vote defer".Split(' '))
    {
        if(file.WaitingForTerms)file=file.Entrust(Oswin).LocalAct("ask");
        var role=file.Cabinet().RequiredRole(id);
        if(role!="Either")file=file.Entrust(Enum.Parse<Role>(role));
        file=file.Act(id);
    }
    var same=s.Farewell(course:file.Succession())!;
    Must(same.Succession.LostEarlier && same.PrimaryDays==file.Cabinet().PrimaryDays &&
        same.SecondaryDays==file.Cabinet().SecondaryDays && same.Archive.Caption.Contains("未复工"));
    var delayed=s.Farewell(true)!;
    Must(delayed.Succession.Deed.Effective-ending.Succession.Deed.Effective==10 &&
        delayed is {PrimaryDays:10,SecondaryDays:5} && s.Capture()==snapshot);
    Must(ending.Archive.Tiles.All(t=>!t.Current && t.Paper==null && pack.Book.Briefs.ContainsKey(t.Title)));
    Must(ending.Archive.Tiles.Single(t=>t.Title=="诺岚的未来").Detail==plan.Tiles.Single(t=>t.Title=="诺岚的未来").Detail);
    Must(s.NewReign(ending.Succession)==null && s.Start(Ilena).Accepted && s.Farewell()==null);
    Run(s,Ilena,new(){["response"]="refer"});
    var prior=s.Capture();
    var administration=s.Planning(Ilena)!;
    Must(administration.Tiles.All(t=>pack.Book.Briefs.ContainsKey(t.Title)));
    Must(s.NewReign(WinterTransfer.Read(WinterTransfer.Original,WinterTransfer.Time(20,59)))==null);
    var successor=s.NewReign(ending.Succession)!;
    Must(successor.Earlier.Tiles.All(t=>!t.Current && t.Paper==null));
    Must(successor.Earlier.Tiles.Select(t=>t.Title).SequenceEqual(administration.Tiles.Select(t=>t.Title)));
    Must(successor.Trust.Length==2 && successor.Trust.All(t=>t.Contains("忠诚")) && successor.Directions.Length>=4);
    Must(prior==s.Capture() && Text(administration)==Text(s.Planning(Ilena)!));
});
Test("两万洛朗只能编一次，全面管理分项，宏观只定方向，托管仍须列案",()=>{
    var manual=Seek(Oswin,"budgetPlan",new(){["bank"]="full"});
    var opening=manual.Ledger()!;
    Must(manual.AllocateWinterBudget(12) && !manual.AllocateWinterBudget(0) && !manual.AllocateWinterBudget(21));
    Must(manual.View().Scene!.Choices.Single(t=>t.Id=="divide").Detail.Contains("12,000"));
    storage.Save("apportion",manual.Capture());
    var copy=storage.Load("apportion");
    Must(copy.Active!.ReliefThousands==12 && copy.Ledger()!.NextRelief==0 && !copy.Ledger()!.BudgetApproved);
    Choose(copy,"divide");
    var submitted=copy.Ledger()!;
    Must(submitted is {NextRelief:12000,NextWorks:8000,BudgetApproved:false} && submitted.Paid==opening.Paid &&
        submitted.Reserve==opening.Reserve && !copy.AllocateWinterBudget(4));
    Run(copy,Oswin);Run(copy,Ilena);
    var authorized=copy.Ledger()!;
    Must(authorized is {NextRelief:12000,NextWorks:8000,BudgetApproved:true});
    var fork=copy.Fork(WinterSaves.NewKey(),"重编分项","",Oswin,"budgetPlan");
    Advance(fork,"budgetPlan");
    Must(fork.Active!.ReliefThousands==12 && fork.AllocateWinterBudget(3));
    Choose(fork,"divide");Run(fork,Oswin);
    Must(fork.Ledger() is {NextRelief:3000,NextWorks:17000} && copy.Ledger()!.NextRelief==12000 &&
        fork.IsDone(Ilena) && fork.ReviewAid()!.Days.SequenceEqual(copy.ReviewAid()!.Days));
    foreach(var route in new[]{new Dictionary<string,string>{["bank"]="assisted"},new(){["bank"]="full",["downgrade"]="assisted"}})
    {
        var next=Seek(Oswin,"budgetPlan",route);
        Must(!next.AllocateWinterBudget(10) && !next.Answer("budgetPlan","divide").Accepted);
        Choose(next,"works");Must(next.Ledger() is {NextWorks:20000,NextRelief:0});
    }
    var auto=New();Run(auto,Oswin);
    Must(auto.Ledger() is {NextWorks:0,NextRelief:20000,BudgetApproved:true});
});
Test("年终两册各取一次，居民评价、当前议会与旧投票的证据分开",()=>{
    foreach(string deal in new[]{"favor","open","none","talk"})
    {
        var s=New();
        Run(s,Oswin,new(){["deal"]=deal,["shift"]="focus"});
        Must(s.Sentiment()==null && s.ReviewFreight(SupportingFiles.Both,InquiryOffice.Special)==null);
        Run(s,Ilena);
        var initial=s.Capture();var day=s.ReviewAid()!.Days[^1];
        var survey=s.Sentiment()!;
        Must(survey.Received==day.Delivered && survey.Needy==20 && survey.Towns.Length==20);
        var steps=new[]{"receipt","start","finish","trace"};
        var unproven=s.ReviewFreight(SupportingFiles.Recorded,InquiryOffice.Special,steps)!;
        Must(!unproven.PayeeKnown && !unproven.AgreementKnown && !unproven.Proven);
        var paid=s.ReviewFreight(SupportingFiles.Receipt,InquiryOffice.Special,steps)!;
        Must(paid is {PayeeKnown:true,AgreementKnown:false,MayRefer:false});
        var both=s.ReviewFreight(SupportingFiles.Both,InquiryOffice.Special,steps)!;
        Must(both.Proven==(deal=="favor") && both.MayRefer==both.Proven);
        var ordinary=s.ReviewFreight(SupportingFiles.Both,InquiryOffice.BeforeBreak,"receipt")!;
        Must(ordinary.PayeeKnown && ordinary.Choices.All(x=>x.Id!="start"));
        var p=s.Sentiment("official",800,20)!.Towns;
        var q=s.Sentiment("expanded",1000,0)!.Towns;
        Must(p[4].Support!.Percent<q[4].Support!.Percent && p[4].Support!.NationalPercent<q[4].Support!.NationalPercent &&
            p[4].Loyalty==q[4].Loyalty && p[4].Council.SequenceEqual(q[4].Council) &&
            p.Count(t=>t.Support!.Groups.Length==10)==20 && s.Capture()==initial);
    }
});
Test("不扩建仍须计算原有工日和赊购前的缺口",()=>{
    var s=New();Run(s,Oswin,new(){["yard"]="skip",["coal"]="import"});Run(s,Ilena);
    var first=s.Sentiment(alternativeReceived:800)!;
    var second=s.Sentiment(alternativeReceived:800,alternativeShortfall:20)!;
    Must(first.Needy==100 && first.Towns[4].Support!.Groups[2].Percent<second.Towns[4].Support!.Groups[2].Percent);
});
Test("试演索引对应本次各章，直达对照条目可复算",()=>{
    var index=WinterCatalogue.All;
    string[] pages=["","samples","supply","relief","projects","vote","decade","season","mandate","ending","chancellor",
        "ministry","confidence","transfer","hearing","economy","office","politics","news","negotiation","pressure"];
    var views=new Dictionary<string,string[]>{
        ["economy"]=[..Nolan.Core.Winter.Economy.WinterMarket.Comparisons(),..Nolan.Core.Winter.Economy.WinterMarket.AdditionalComparisons()],
        ["office"]=[..WinterOffice.Comparisons(),..WinterCivilPoll.Comparisons()],
        ["politics"]=Nolan.Core.Winter.Politics.WinterCabinet.Comparisons()};
    foreach(var entry in index)
    {
        Must(pages.Contains(entry.Target));
        if(views.TryGetValue(entry.Target,out var results))
            Must(entry.Row<results.Length && results[entry.Row].Contains('\n'));
        else Must(entry.Row==0);
    }
    Must(index[46].Title.Contains("二十城") && index[47].Target=="hearing");
});
Test("收讫簿二十份试验单逐日比对，调换顺序有收益，已被阻断的改答不偷办",()=>{
    var examples=WinterExamples.All;
    var locked=New();
    var original=Text(locked.Capture());
    foreach(var sample in examples)
    {
        var parallel=WinterSession.Rehearse(pack,sample);
        var normal=New();
        var picks=sample.Picks.ToDictionary(StringComparer.Ordinal);
        Run(normal,Oswin,picks);
        Run(normal,Ilena,picks);
        var actual=normal.ReviewAid()!;
        Must(parallel.Unused.Length==0 && parallel.Sheet.Days.SequenceEqual(actual.Days) &&
            actual.Street==parallel.Sheet.Street,sample.Name);
        Must(parallel.Record.All(s=>s.Selected.Allowed && s.Scene.Choices.Length>=2 &&
            normal.Capture().Finished.SelectMany(c=>c.Orders).Single(x=>x.Scene==s.Scene.Id).Choice==s.Selected.Id));
    }
    foreach(var (worker,client,id) in new[]{(true,true,"witness"),(true,false,"witness"),(false,true,"envelope")})
    {
        var approved=WinterSession.Rehearse(pack,examples[1] with{WorkersFirst=worker,ClientFirst=client});
        Must(approved.Sheet.Days[^1].Delivered==1000 && approved.Sheet.EndingId==id,"材料先交");
    }
    var changed=WinterSession.Rehearse(pack,examples[13] with{Picks=examples[13].Picks.SetItem("vote","no")});
    Must(changed.Unused.Length==2 && changed.Sheet.EndingId=="none" && Text(locked.Capture())==original,"否决后仍能退回或进度被覆盖");
});
Test("五人封卷以后可选生涯，只录自己经手且原卷可回看的内容",()=>{
    var s=New();
    foreach(var role in Enum.GetValues<Role>())
    {
        Must(s.Career(role)==null);
        Run(s,role);
        string before=Text(s.Capture());
        var life=s.Career(role)!;
        var mine=s.Read(role).Archive.Where(a=>a.Record!=null).Select(a=>a.Record!).ToArray();
        Must(life.Who==role && life.Notes.Length>=6 && life.Notes[0].Minute==life.First &&
            life.Notes[^1].Minute==life.Last && life.Notes[^1].Body==s.LastEnding().Body &&
            life.Notes.All(n=>n.Original==null || mine.Contains(n.Original)) &&
            life.Notes.Select(t=>t.Minute).SequenceEqual(life.Notes.Select(t=>t.Minute).Order()) &&
            Text(s.Career(role)!)==Text(life) && Text(s.Capture())==before,"封卷正文或查阅权限有误 "+role);
    }
    Must(s.Career(Oswin)!.Notes.Any(n=>n.Origin=="当期原报") && s.Career(Oswin)!.Notes.Any(n=>n.Origin=="迟到的补报"));
    var old=Text(s.Career(Karla)!);
    var other=s.Fork("career","只改印数","",Karla,"print");
    Must(other.Career(Karla)==null);
    var pick=s.Capture().Finished.Single(c=>c.Role==Karla).Orders.Single(o=>o.Scene=="print").Choice;
    Run(other,Karla,new(){["print"]=pick=="issue"?"circle":"issue"});
    Must(Text(s.Career(Karla)!)==old && Text(other.Career(Karla)!)!=old);
});
Test("迟到的消息分开抵达与知情，五人同一历史只写一段兄妹后日谈",()=>{
    var s=New();
    Run(s,Oswin); Run(s,Ilena);
    Must(s.Later()==null && pack.Book.Interlude.Concat(pack.Book.Accession).All(p=>!p.Date.Contains("数月后")));
    Run(s,Karla,new(){["print"]="circle"}); Run(s,Celestin); Run(s,Mathilde);
    Must(s.Postscript()[1].Title=="第六十一份");
    HearingChecks.LateNews(s,storage);
});
Test("担保答复、交卷、失约、危机反制、罢免程序和收束后的必答",WinterNegotiationChecks.Run);
Test("危机演练只存起案和已答操作，读回仍停在十四日会谈，损坏页可退回",()=>{
    var trial=WinterNegotiation.Apply(WinterNegotiation.Start().Save,"offer");
    var wait=WinterNegotiation.Apply(trial.Save,"next");
    Must(wait.Locked && wait.Day==14 && wait.EventKey=="negJosef");
    string key=WinterSaves.NewKey();
    storage.SaveTalk(key,0,wait.Save);
    var session=new WinterSaves(saveRoot,pack);
    var reload=session.LoadTalk(key,0)!;
    Must(Text(WinterNegotiation.Restore(reload))==Text(wait));
    Must(session.LoadTalk(key,1)==null && session.LoadTalk("other",0)==null);
    var next=WinterNegotiation.Apply(reload,"study");
    session.SaveTalk(key,0,next.Save);
    Must(Text(session.LoadTalk(key,0)!)==Text(next.Save));
    string file=Path.Combine(saveRoot,"paper-talk-"+key+"-0.json");
    File.WriteAllText(file,"[");
    bool failed=false;
    try{session.LoadTalk(key,0);}catch(InvalidDataException){failed=true;}
    Must(failed && Text(session.LoadTalk(key,0,true)!)==Text(wait.Save));
    var restored=session.ResumeTalk(key,0);
    Must(restored.Backup && Text(restored.Mark!)==Text(wait.Save) && File.ReadAllText(file)=="[");
    Must(session.ResumeTalk("other",0)==(null,false));
    session.SaveTalk(key,0,next.Save);
    Must(Text(session.LoadTalk(key,0,true)!)==Text(wait.Save));
    var latest=session.ResumeTalk(key,0);
    Must(!latest.Backup && Text(latest.Mark!)==Text(next.Save));
});
Test("六册五篇各试两案，预交先于唱票，家属意见只计一次",()=>HearingChecks.Floor(pack));
Test("调卷三答、相抵送达、现场撤令、声明、赔偿与交接按次序入卷",HearingChecks.Routes);
Test("签前签后各存一份，本人改选另卷，损坏副本可退回",()=>HearingChecks.Paper(storage,saveRoot));
Test("两令到齐才点亮二十城，同一页公函的费用、权限、日历与临时状态",HearingChecks.CityTable);
Test("伊蕾娜从原来当天改选，收到原协议后取消或另开，退位须由本人补完",()=>HearingChecks.Countermand(storage));
Test("二十城均已调人，查清旧约经费不足的第一步，准许恢复御前原件或独立分卷",()=>HearingChecks.Shortage(storage));
Console.WriteLine($"OK {count} groups, {allScenes.Count}/{pack.Book.Scenes.Length} scenes, {allReplies.Count}/{pack.Book.Scenes.Sum(c=>c.Choices.Length)} replies");
