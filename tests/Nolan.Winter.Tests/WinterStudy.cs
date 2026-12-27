using System.Globalization;
using System.Text;
using Nolan.Core.Winter;
using static Nolan.Core.Winter.Role;
using static Nolan.Core.Winter.WinterTime;

// 使用五篇的正式查询和作答入口。实验不接触本机玩家目录，不绕过前置替人物加钱或补证。
internal static class WinterStudy
{
    private static IEnumerable<Role[]> Orders(Role[] roles)
    {
        if(roles.Length==0){yield return [];yield break;}
        foreach(var role in roles)
            foreach(var rest in Orders(roles.Where(x=>x!=role).ToArray()))yield return [role,..rest];
    }
    private static void Check(bool accepted,string detail)
    {
        if(!accepted)throw new InvalidOperationException(detail);
    }
    private static void Play(WinterSession session,Role who,IReadOnlyDictionary<string,string> answers)
    {
        if(session.Active==null)Check(session.Start(who).Accepted,who.ToString());
        for(int i=0;session.Active!=null;i++)
        {
            Check(session.Active.Role==who && i<42,"人物接管失败");
            if(session.Active.Pending==null)Check(session.Next().Accepted,"未能抵达事件");
            var e=session.View().Scene!;
            string key=answers.GetValueOrDefault(e.Id)??e.Choices.First(o=>o.Allowed).Id;
            var response=session.Answer(e.Id,key);
            Check(response.Accepted,e.Id+"/"+key+"  "+response.Feedback);
        }
    }
    private static string StampOf(ReliefDay? day)=>day==null?"—":Date(day.Minute).ToString("MM.dd",CultureInfo.InvariantCulture);
    private static string Row(string name,ReliefReview review)
    {
        var end=review.Days[^1];
        int already=800;
        foreach(var d in review.Days)
        {
            Check(d.Delivered==already+d.Today && d.Delivered is >=800 and <=1000 && d.Today>=0 &&
                d.Distributed==10m*(d.Delivered-800) && d.AtCity>=d.Distributed && d.AtCity<=d.Grant,
                $"账簿有差额 {name} {d}");
            if(d.Today>0)Check(d.Cargo && d.Verified && d.Listed>=d.Delivered,"发放条件不足 "+name);
            already=d.Delivered;
        }
        return $"| {name} | {StampOf(review.Days.FirstOrDefault(d=>d.Cargo))} | {StampOf(review.Days.FirstOrDefault(d=>d.Today>0))} | {end.AtCity:0.##} | {end.Distributed:0.##} | {end.Owed:0.##} | {end.Remainder:0.##} | {end.Delivered} | {1000-end.Delivered} |";
    }
    public static void Create(WinterPack pack, bool compare)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        int serial=0;
        WinterSession New(int group=2)=>WinterSession.Create(pack,"study-"+(++serial),2,group);
        var notes=new StringBuilder();
        void Write(string line="")=>notes.AppendLine(line);
        var top=new Dictionary<string,string>();
        var stories=new HashSet<string>();
        Write("# 白榆的收讫簿　逐日复算");
        Write();
        Write("本表由 [复算程序](../../tests/Nolan.Winter.Tests/WinterStudy.cs) 经由各篇正常作答、快照恢复和复盘入口生成。用试演组丙和随机种子 2。每个故事沿第一项可办答复继续，除非表内另列变化。试算不消耗玩家的记录。");
        Write();
        Write("## 一次改变一处，或依次改变表里写出的几处");
        Write();
        Write("先办奥斯温，再办伊蕾娜。起点是工务优先、完全托管、监察先行、交叉核册、交办仓场、分时放行、进口煤、冬赈优先、正式复核承诺、决胜赞成并签准、调卷先问用途、常递、誊写一班、先安置、催办、入户、补登。原册八百户已经签收。追加上限两千洛朗，每户十洛朗。");
        Write();
        Write("日期为结算后首次看见变化的零时。年终数统计到 1029 年元旦零时。钱款均以洛朗计，表中实发只算追加部分，实领户数含原册。");
        Write();
        Write("| 改变的决定 | 货到 | 首次补领 | 转市库 | 实发 | 中央欠付 | 市库尚余 | 实领户 | 未领户 | 元旦的白榆 |");
        Write("|---|---|---|---:|---:|---:|---:|---:|---:|---|");
        var traces=new List<(string Name,ReliefReview Data)>();
        void Trace(string title, int? expected=null, params string[] choices)
        {
            var s=New();
            top.Clear();
            foreach(var entry in choices)
            {
                var pair=entry.Split('=');
                top.Add(pair[0],pair[1]);
            }
            Play(s,Oswin,top);Play(s,Ilena,top);
            foreach(var item in top)Check(s.Capture().Finished.SelectMany(c=>c.Orders)
                .Any(o=>o.Scene==item.Key && o.Choice==item.Value),$"{title} 未真正触发 {item.Key}");
            var review=s.ReviewAid()!;
            Check(expected==null || expected==review.Days[^1].Delivered,title+" 结果改变");
            stories.Add(review.EndingId);
            Check(!review.Street.Text.Contains('{'),"元旦短篇占位未填入");
            Write(Row(title,review)+" "+review.Street.Title+" |");traces.Add((title,review));
        }
        Trace("基准",1000);
        Trace("改为对账",982,"probe=books");
        Trace("对账并连续誊写",1000,"probe=books","copies=repeat");
        Trace("只用原件",null,"copies=none");
        Trace("不催办",null,"expedite=no");
        Trace("先留核册组",null,"plan=ledger");
        Trace("仅保留原册",800,"response=hold");
        Trace("等煤",944,"coal=wait");
        Trace("等煤并绕行",980,"coal=wait","route=reroute");
        Trace("等煤且不扩建",872,"coal=wait","yard=skip");
        Trace("等煤，改研究余热",null,"coal=wait","study=heat");
        Trace("先办预算，十二月签准",1000,"agenda=budget");
        Trace("退回一次，十二月签准",1000,"seal=return");
        Trace("二次退回",800,"seal=return","reviewSeal=return");
        Trace("决胜反对",800,"vote=no");
        Trace("全托管，改走急递",1000,"travel=rush");
        Trace("全面管理，常递",1000,"bank=full");
        Trace("全面管理，急递不借",999,"bank=full","travel=rush");
        Trace("全面管理，急递加授信",1000,"bank=full","travel=loan");
        Trace("全面管理，急递不借，只对账",982,"bank=full","travel=rush","probe=books");
        Write();
        Write("## 改变后四人的出场顺序");
        Write();
        Write("这组统一改用对账，保留一班誊写。卡拉取得具名许可，塞莉斯汀受托交件。每次接管都由上一份快照恢复。封卷后再收到的材料不得改写旧卷。逐项核对每日领取、签名和文书。若有材料后来才到，则从该卷另开分支，回到「第八百零一户」，保留原先对账选择，重做补登。");
        Write();
        Write("| 奥斯温之后 | 旧卷已使用 | 原实领 | 封卷后补到 | 另开后实领 |");
        Write("|---|---|---:|---|---:|");
        top.Clear();top["probe"]="books";
        var opening=New();Play(opening,Oswin,top);
        int full=0,late=0,improved=0,runs=0;
        foreach(var order in Orders([Ilena,Karla,Celestin,Mathilde]))
        {
            var session=WinterSession.Restore(pack,opening.Capture());
            ReliefReview? locked=null;
            foreach(var role in order)
            {
                Play(session,role,top);
                session=WinterSession.Restore(pack,session.Capture());
                if(role==Ilena)locked=session.ReviewAid();
            }
            Check(session.Complete && locked!=null,"未合卷");
            var end=session.ReviewAid()!;
            Check(end.Days.SequenceEqual(locked!.Days),"封卷后有实际收支变化");
            _=Row("旧卷",end);
            stories.Add(end.EndingId);
            Check(end.Street==locked.Street,"旧卷街景被后来信件改写");
            string evidence=string.Join("、",order.TakeWhile(p=>p!=Ilena).Where(p=>p is Karla or Celestin)
                .Select(p=>p==Karla?"证词":"委托"));
            var extra=session.AdditionalMaterial();
            string after="—";
            int first=end.Days[^1].Delivered;
            if(first==1000)full++;
            if(extra!="")
            {
                var branch=session.Fork("new-"+(++serial),"补正","",Ilena,"response");
                Play(branch,Ilena,top);
                var replay=branch.ReviewAid()!;
                _=Row("新卷",replay);
                int final=replay.Days[^1].Delivered;
                Check(final==1000 && branch.Complete && session.ReviewAid()!.Days.SequenceEqual(end.Days),"分支得到的材料或账簿不符");
                after=final.ToString();
                if(final>first)improved++;
                late++;
            }
            string names=string.Join(" → ",order.Select(p=>pack.Person(p).Name));
            Write($"| {names} | {(evidence==""?"无":evidence)} | {first} | {(extra==""?"—":extra)} | {after} |");
            runs++;
        }
        Check(stories.SetEquals(pack.Book.StreetEndings.Keys),"未见过的元旦短篇 "+string.Join(",",pack.Book.StreetEndings.Keys.Except(stories)));
        Check(runs==24 && full==16 && late==16 && improved==8,"接管统计与逐日核查不符");
        Write();
        Write($"共 {runs} 种出场顺序，原卷有 {full} 种发清，{runs-full} 种只发到 982 户。{late} 种有材料晚到，其中 {improved} 种重开后增加了实领户数，另 {late-improved} 种原先已经发清。各次重开均保留旧卷。此处穷举了次序，不能据此估计玩家达成概率。");
        Write();
        Write($"两组试验共读到 {stories.Count} 种元旦街景。原卷各自保留当时的短篇，无须按固定次序游玩。");
        Write();
        Write("## 每天新领几户");
        Write();
        Write("每列对应刚结束的那一天。12 月 31 日的签收计在下一年元旦零时。所列路线在 12 月 25 日以前均无新增签收。");
        Write();
        Write("| 改变的决定 | 25 | 26 | 27 | 28 | 29 | 30 | 31 |");
        Write("|---|---:|---:|---:|---:|---:|---:|---:|");
        foreach(var trace in traces)
        {
            Check(trace.Data.Days.Take(25).All(x=>x.Today==0),"补发时间改变");
            Write($"| {trace.Name} | "+string.Join(" | ",trace.Data.Days.Skip(25).Select(x=>x.Today))+" |");
        }
        Write();
        Write("在仓库根目录执行 `dotnet run --project tests/Nolan.Winter.Tests -c Release -- --study`，新表写入 `artifacts/checks/白榆收讫簿.md`。程序只读游戏内容，只写这份本地统计。");
        string path=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../artifacts/checks/白榆收讫簿.md"));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path,notes.ToString().ReplaceLineEndings("\n"),new UTF8Encoding(false));
        if(compare)
        {
            string reference=Path.Combine(Path.GetDirectoryName(path)!,"../../docs/winter/白榆收讫簿.md");
            Check(File.ReadAllText(path)==File.ReadAllText(reference).ReplaceLineEndings("\n"),"逐日记录与预期不一致，请核对本次实测。");
        }
        Console.WriteLine($"OK study {traces.Count} conditions, {runs} orders, {late} new branches, {improved} changes");
    }
}
