using System.Collections.Immutable;
using Nolan.Core.Chance;
using static Nolan.Core.Winter.WinterTime;

namespace Nolan.Core.Winter;

/// <summary>模拟不访问文件或墙钟。所有入口都通过带事件编号的 Answer 提交选择。</summary>
public sealed partial class WinterSession
{
    private readonly WinterPack _pack;
    private WinterSave _save;
    public WinterSave Capture() => _save;
    public Chapter? Active => _save.Active;
    public bool Complete => _save.Finished.Length == 5 && Active == null;
    public bool IsDone(Role who) => _save.Finished.Any(c => c.Role == who);
    public bool CanStart(Role who) => Enum.IsDefined(who) && Active == null && !IsDone(who) &&
        (who == Role.Oswin || IsDone(Role.Oswin));
    public bool MustRevisit(Role who) => _save.Revisit.Any(c => c.Role == who);

    private WinterSession(WinterPack pack, WinterSave save) => (_pack, _save) = (pack, save);

    public static WinterSession Create(WinterPack pack, string id, ulong seed = 2, int origin = 2,
        string name = "白榆的第一个冬天", string notes = "")
    {
        var w = new WinterSave(pack.Book.Edition, id, name, notes, null, seed, origin);
        return Restore(pack, w);
    }

    public static WinterSession Restore(WinterPack pack, WinterSave save, ulong? newSeed = null)
    {
        if (save.Edition != pack.Book.Edition || string.IsNullOrWhiteSpace(save.Id) ||
            string.IsNullOrWhiteSpace(save.Name) || save.Origin is < 0 or > 2 ||
            save.Finished.IsDefault || save.Revisit.IsDefault || save.Revision < 0 || save.Serial < 0 ||
            save.Name.Length>32 || save.Notes==null || save.Notes.Length>150 || save.Id.Length>56 ||
            save.Parent==save.Id || (save.Revision==0)!=(save.Parent==null) || save.Parent is {Length:0} ||
            save.Finished.Any(c=>c==null) || save.Revisit.Any(c=>c==null) ||
            save.Replaced!=null && (save.StartingPoint!=null || save.Active?.Role!=save.Replaced.Role || save.Parent==null) ||
            save.StartingPoint!=null && (save.Active?.Role!=save.StartingPoint.Role || save.Active.Minute<save.StartingPoint.Minute))
            throw new InvalidDataException("试演存档版本或历史标识不符。");

        var chapters = save.Finished.Concat(save.Revisit).Concat(save.Active is {} a ? [a] : Array.Empty<Chapter>()).ToArray();
        if (chapters.Select(x => x.Role).Distinct().Count() != chapters.Length ||
            save.Finished.Length != 0 && save.Finished.All(c => c.Role != Role.Oswin) && save.Active?.Role != Role.Oswin ||
            save.Active is { Role: not Role.Oswin } && save.Finished.All(c => c.Role != Role.Oswin))
            throw new InvalidDataException("人物接管记录不相容。");
        if (save.Revisit.Any(x=>x.Role==Role.Oswin) || save.Revisit.Length>0 && save.Parent==null ||
            chapters.Any(c=>c.Role!=Role.Oswin) && !chapters.Any(c=>c.Role==Role.Oswin))
            throw new InvalidDataException("缺少本历史的起始篇章。");
        foreach (var ch in chapters.Concat(new[] {save.Replaced,save.StartingPoint}.OfType<Chapter>()))
        {
            bool ended=save.Finished.Contains(ch) || ch==save.Replaced;
            if (!Enum.IsDefined(ch.Role) || ch.Orders.IsDefault || ch.Reports.IsDefault ||
                ch.Minute < At(pack.Person(ch.Role).Start) || ch.Minute > At(10102) ||
                ch.Speed is not (1 or 4 or 12) || ch.DeliveredReports < 0 || ch.DeliveredReports > ch.Reports.Length ||
                ch.FinalTitle==null || ch.FinalText==null || ch.Playing && ch.Role>=Role.Celestin ||
                ch.DraftPlan is not ("a" or "b" or "old") || ch.DraftRevision is <0 or >15 ||
                ch.DraftRevision!=0 && (ch.DraftPlan=="old" || ch.Minute<At(1001,10) || ch.Role!=Role.Oswin) ||
                ch.PriorMeeting && (ended || ch.Role<Role.Celestin || ch.ReviewedAt==null) ||
                ch.ReviewedAt>ch.Minute || ch.ReviewedAt<0 || ch.YardRoll!=null && (ch.Role!=Role.Oswin||ch.Minute<At(921)) ||
                ch.Reports.Any(x => x==null || x.At<0 || x.At > ch.Minute || string.IsNullOrWhiteSpace(x.Heading) ||
                    string.IsNullOrWhiteSpace(x.Text) || x.Details.IsDefault ||
                    x.Details.Any(d=>d==null || string.IsNullOrWhiteSpace(d.Author) ||
                        string.IsNullOrWhiteSpace(d.Heading) || string.IsNullOrWhiteSpace(d.Text))) || ch.Orders.Any(x => x==null || x.Scene==null || x.At > ch.Minute) ||
                !ch.Reports.Select(x=>x.At).SequenceEqual(ch.Reports.Select(x=>x.At).Order()) ||
                ch.Reports.DistinctBy(x=>(x.At,x.Annual,x.Addendum)).Count()!=ch.Reports.Length ||
                ch.Orders.DistinctBy(x => x.Scene).Count() != ch.Orders.Length)
                throw new InvalidDataException("人物进度或报告无效。");
            var story = pack.For(ch.Role);
            if (ch.Index < 0 || ch.Index > story.Length ||
                ended != (ch.Index == story.Length) || ended != (ch.FinalTitle.Length!=0) || ended!=(ch.FinalText.Length!=0) ||
                ended && (ch.Playing || ch.Minute!=story[^1].When || !ch.Knows(story[^1].Id)) ||
                (save.Revisit.Contains(ch) || save.StartingPoint==ch) && (ch.Playing || ch.Pending!=null || ch.ReviewedAt==null) ||
                ch.Index>0 && story[ch.Index-1].When>ch.Minute ||
                ch.Pending != null && (ch.Playing || ch.Index == story.Length ||
                    ch.Pending != story[ch.Index].Id || ch.Minute != story[ch.Index].When) ||
                ch.Index < story.Length && ch.Minute > story[ch.Index].When)
                throw new InvalidDataException("事件游标不符。");
            int last = -1;
            foreach (var order in ch.Orders)
            {
                if (ch.Role == Role.Ilena && order.Scene is "_workers" or "_petition")
                {
                    if (!ch.Knows("response") || order.At!=At(order.Scene=="_workers"?1212:1217,18) ||
                        order.Choice!="received" || order.Won || order.Record!=null || order.Revision!=0)
                        throw new InvalidDataException("证据接收时点不符。");
                    continue;
                }
                var i = story.FindIndex(x => x.Id == order.Scene);
                if (i <= last || i >= ch.Index || story[i].When != order.At ||
                    story[i].Choices.All(x => x.Id != order.Choice) || order.Record is not {} doc ||
                    doc.Scene!=order.Scene || doc.When!=order.At || doc.Title!=story[i].Title ||
                    doc.Source!=story[i].Channel || doc.Illustration!=story[i].Painting || doc.Subject!=WinterReading.Section(story[i]) ||
                    string.IsNullOrWhiteSpace(doc.Text) || string.IsNullOrWhiteSpace(doc.Receipt) || string.IsNullOrWhiteSpace(doc.Decision) ||
                    order.Won && (order.Scene!="deal" || order.Choice!="talk") || order.Revision is <0 or >15 ||
                    order.Revision!=0 && (order.Scene!="tax" || order.Choice=="old" || order.Revision!=ch.DraftRevision))
                    throw new InvalidDataException("决定与当前剧本不相容。");
                last = i;
            }
            CheckJournal(ch,story);
        }
        var session = new WinterSession(pack, newSeed is {} seed ? save with { Seed = seed } : save);
        if (session.Active is { } active)
        {
            var f = session.Facts(active);
            if (active.Pending != null && !f.Applies(active.Pending))
                throw new InvalidDataException("没有相应的待答事件。");
        }
        return session;
    }

    private WinterFacts Facts(Chapter c) => new(_pack,_save,c);
    private void Set(Chapter ch) => _save = _save with { Active = ch, Serial = _save.Serial + 1 };

    public Turn Start(Role who)
    {
        if (!CanStart(who)) return Turn.Reject("请先完成当前篇章。新历史从奥斯温开始。");
        var ch = _save.Revisit.FirstOrDefault(c => c.Role == who);
        _save = _save with { Revisit = _save.Revisit.RemoveAll(c => c.Role == who), StartingPoint = ch };
        Set(ch ?? new Chapter(who, At(_pack.Person(who).Start)));
        return Turn.Ok(ch == null ? _pack.Person(who).Motto : "沿用分歧前的经历，从须重新决定的地方继续。");
    }

    public WinterSave WithoutAttempt()
    {
        if(Active == null)throw new InvalidOperationException("没有正在进行的篇章。");
        return _save with {
            Active=null,Serial=_save.Serial+1,
            Finished=_save.Replaced==null?_save.Finished:_save.Finished.Add(_save.Replaced),
            Revisit=_save.StartingPoint==null?_save.Revisit:_save.Revisit.Add(_save.StartingPoint),
            StartingPoint=null,Replaced=null
        };
    }

    public bool Play(bool on, int? speed = null)
    {
        if (Active is not {} ch || speed.HasValue && speed is not (1 or 4 or 12) ||
            on && (ch.Pending != null || ch.Role >= Role.Celestin)) return false;
        Set(ch with { Playing = on, Speed = speed ?? ch.Speed });
        return true;
    }

    public Turn Next() => AdvanceTo(At(10102));

    /// <summary>可一次跨过多月。月末结清 → 生成不可变原报 → 新月零时取档 → 通知 → 新事项。</summary>
    public Turn AdvanceTo(int target)
    {
        if (Active is not {} before || target < before.Minute || before.Pending != null)
            return Turn.Reject("请先处理眼前的事情。");
        var ch = before with { DeliveredReports = before.Reports.Length };
        var months = ImmutableArray.CreateBuilder<WinterSave>();
        var scenes = _pack.For(ch.Role);
        while (ch.Index < scenes.Length)
        {
            var e = scenes[ch.Index];
            int month = NextMonth(ch.Minute);
            int due = Math.Min(e.When, target);
            if (month <= due)
            {
                var reports = WinterReading.CloseMonth(new WinterFacts(_pack,_save,ch with { Minute = month - 1 },closingMonth:true));
                ch = ch with { Minute = month, Reports = ch.Reports.AddRange(reports) };
                months.Add(_save with { Active = ch, Serial = _save.Serial + 1 });
                ch = ch with { DeliveredReports = ch.Reports.Length };
                continue;
            }
            ch = ch with { Minute = due };
            if (e.When > target) break;
            if (e.Id == "route" && ch.Orders.Any(a => a.Scene == "yard" && a.Choice != "skip"))
                ch = ch with { YardRoll = _save.Seed };
            var facts = Facts(ch);
            if (facts.Applies(e.Id))
            {
                if (e.Choices.All(x => facts.Block(e.Id, x.Id) != ""))
                    throw new InvalidOperationException($"事件 {e.Id} 缺少可答选项。");
                ch = ch with { Pending = e.Id, Playing = false };
                break;
            }
            ch = ch with { Index = ch.Index + 1 };
        }
        Set(ch);
        return new Turn(true, "", months.ToImmutable());
    }

    public Turn Answer(string key, string option, int? serial = null)
    {
        if (Active is not { Pending: not null } ch || ch.Pending != key ||
            serial != null && serial != _save.Serial) return Turn.Reject("这份决定已经办过，或尚未送到。");
        var scene = _pack[key];
        if (scene.Role != ch.Role || scene.Choices.FirstOrDefault(o => o.Id == option) is not {} reply)
            return Turn.Reject("无此选择。");
        var f = Facts(ch);
        var reason = f.Block(key, option);
        if (reason.Length > 0) return Turn.Reject(reason);
        bool won = false;
        if (key == "deal" && option == "talk")
        {
            var random = new ChanceSession(_save.Seed);
            random.TryResolve(new("white-elm-fund", "persuade"), 55, out var decision);
            won = decision.Succeeded;
        }
        var updated = ch with { Pending = null, Index = ch.Index + 1,
            Orders = ch.Orders.Add(new Answer(key, option, ch.Minute, won, Revision:key=="tax" && option==ch.DraftPlan && option!="old"?ch.DraftRevision:0)) };
        var now = Facts(updated);
        if (key == "supplement" || key == "correction")
        {
            var note = new Dispatch(ch.Minute, "十一月补报", WinterReading.Amendment(now), Addendum:true);
            updated = updated with { Reports = updated.Reports.Add(note), DeliveredReports = updated.Reports.Length + 1 };
        }
        if (key == "response")
        {
            if (now.Workers) updated = updated with { Orders = updated.Orders.Add(new("_workers","received",At(1212,18))) };
            if (now.Client) updated = updated with { Orders = updated.Orders.Add(new("_petition","received",At(1217,18))) };
        }
        string receipt = WinterReading.Receipt(now,scene,reply);
        var record = new Reading(key,ch.Minute,scene.Channel,scene.Title,WinterReading.Text(scene.Text,f),
            scene.Painting,WinterReading.Text(reply.Label,f),receipt,WinterReading.Section(scene));
        updated = updated with { Orders = updated.Orders.SetItem(ch.Orders.Length,updated.Orders[ch.Orders.Length] with { Record=record }) };
        if (updated.Index == _pack.For(ch.Role).Length)
        {
            var ending = WinterReading.End(now);
            Finish(updated with { FinalTitle = ending.Title, FinalText = ending.Body });
        }
        else Set(updated);
        return Turn.Ok(receipt);
    }

    public PlayerView View() => WinterReading.View(Facts(Active ?? throw new InvalidOperationException("未选择人物。")));
    public PlayerView Read(Role role) => Active!=null
        ? throw new InvalidOperationException("处理当前人物的经历时不能调阅其他人物的档案。")
        : WinterReading.View(Facts(_save.Finished.Single(c => c.Role == role)));
}

internal static class WinterList
{
    internal static int FindIndex<T>(this ImmutableArray<T> list, Predicate<T> match)
    {
        for(int i=0; i<list.Length; i++) if(match(list[i])) return i;
        return -1;
    }
}
