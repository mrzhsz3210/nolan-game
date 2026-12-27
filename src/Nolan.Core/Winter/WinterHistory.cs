using System.Collections.Immutable;
using static Nolan.Core.Winter.WinterTime;

namespace Nolan.Core.Winter;

/// <summary>正篇进度规则的独立对照。试演的五段只留本机试演记录，不产生以下正篇凭据。</summary>
public enum OswinOutcome { Ordinary, Abdicated, OneParty, Banned, Delegated }
public sealed record Attainment(Role Person, string World, bool Complete, bool Main, bool ByPlayer, bool Compatible);
public sealed record Unlocks(int Segments, bool Others, bool Common, bool TrueEnding);
public static class HistoryRules
{
    public static Attainment Oswin(string world, OswinOutcome outcome) => new(Role.Oswin, world,
        true, outcome == OswinOutcome.Abdicated, outcome != OswinOutcome.Delegated, true);

    // 相同文书只提供事实。兄妹分别玩到这个节点，才各自在本人的经历里记一次。
    public static Attainment AtTransfer(string world, Role chapter, TransferView record, bool played)
    {
        if (string.IsNullOrWhiteSpace(world)) throw new ArgumentException("缺少交接所属的历史。", nameof(world));
        return chapter switch
        {
            Role.Oswin => new(chapter,world,record.HandedOver,played && record.PersonalRetirement,
                played && (!record.HandedOver || record.PersonalRetirement),true),
            Role.Ilena => new(chapter,world,played && (record.HandedOver || record.LostEarlier),
                played && record.RetainsEligibility,played,true),
            _=>throw new ArgumentException("只记交接当事人。",nameof(chapter))
        };
    }

    public static Unlocks Assess(string world, IEnumerable<Attainment> entries)
    {
        var records = entries.Where(x => x.World == world && x.Compatible && x.Complete && Enum.IsDefined(x.Person)).ToArray();
        int count = records.Select(x => x.Person).Distinct().Count();
        bool hero = records.Any(x => x.Person == Role.Oswin);
        return new(count, hero, count == 5, count == 5 && records.Where(x => x.ByPlayer && x.Main)
            .Select(x => x.Person).Distinct().Count() == 5);
    }

    public enum Resolution { Unseen, Discussed, Approved, Denied, Deferred }
    public sealed record Authority(Resolution Decision, int Available, int? SignedAt, int? PaidAt, int? OpenedAt);
    public sealed record TimedRights(bool Prepare, bool ProxyMayDecide, bool Pay, bool Enjoy);
    public static TimedRights Inspect(Authority file, int minute, int edict)
    {
        bool permitted = minute >= edict && minute >= file.Available && file.Decision != Resolution.Denied;
        bool approved = file.Decision == Resolution.Approved && file.SignedAt <= minute;
        return new(permitted, permitted && file.Decision is Resolution.Unseen or Resolution.Discussed,
            permitted && approved && file.PaidAt is null, approved && file.PaidAt <= minute && file.OpenedAt <= minute);
    }
}

public sealed partial class WinterSession
{
    // 只从真实的已完成人物节点开分支。父节点的输入、未决事项与文书均保持原貌。
    public WinterSession Fork(string id, string name, string notes, Role? replay = null, string? from = null)
    {
        if (Active != null || _save.Finished.Length == 0 || string.IsNullOrWhiteSpace(id) || id == _save.Id ||
            string.IsNullOrWhiteSpace(name) || name.Length > 32 || notes.Length > 150)
            throw new InvalidOperationException("请在篇章结束后另取历史名称。");
        var previous = replay == null ? null : _save.Finished.Single(x => x.Role == replay);
        var child = _save with { Parent = _save.Id, Id = id, Name = name.Trim(), Notes = notes.Trim(),
            Revision = _save.Revision + 1, Serial = _save.Serial + 1, Replaced = previous };
        if (previous != null)
        {
            var opening = from == null ? new Chapter(previous.Role, At(_pack.Person(previous.Role).Start)) :
                Until(previous, from);
            child = child with { Finished = child.Finished.Remove(previous), Active = opening };
        }
        return Restore(_pack, child);
    }

    private Chapter Until(Chapter previous, string key)
    {
        var cut = _pack[key];
        if (cut.Role != previous.Role || !previous.Knows(key)) throw new InvalidOperationException("未取得此处的经历。");
        var earlier = previous.Orders.TakeWhile(o => o.Scene != key).Where(o => !o.Scene.StartsWith('_')).ToImmutableArray();
        var letters = previous.Reports.Where(x => x.At < cut.When || x.At == cut.When && !x.Addendum).ToImmutableArray();
        return new Chapter(previous.Role, cut.When) { Index = _pack.For(previous.Role).FindIndex(e => e.Id == key),
            Orders = earlier, Reports = letters, DeliveredReports = letters.Length, Speed = previous.Speed,
            YardRoll = cut.When >= At(921) ? previous.YardRoll : null, ReviewedAt = cut.When,
            DraftPlan = cut.When >= At(1001,10) ? previous.DraftPlan : "b",
            DraftRevision = cut.When >= At(1001,10) ? previous.DraftRevision : 0,
            ReliefThousands = cut.When>=At(1022,9)?previous.ReliefThousands:10 };
    }

    private void Finish(Chapter chapter)
    {
        var prior = _save.Replaced;
        bool met = _save.StartingPoint?.PriorMeeting==true;
        chapter=chapter with {PriorMeeting=false};
        var next = _save with { Active = null, Replaced = null, StartingPoint = null, Serial = _save.Serial + 1,
            Finished = _save.Finished.Add(chapter) };
        static string Choice(Chapter? c, string s) => c?.Orders.FirstOrDefault(x => x.Scene == s)?.Choice ?? "";
        bool Changed(params string[] keys) => prior != null && keys.Any(k => Choice(prior,k)!=Choice(chapter,k));
        void Require(Role role, string key)
        {
            var done = next.Finished.FirstOrDefault(x => x.Role == role);
            var old = done ?? next.Revisit.FirstOrDefault(x => x.Role == role);
            if (old is null) return;
            var book = _pack.For(role);
            int target = book.FindIndex(x=>x.Id==key);
            int keep = Math.Min(target,old.Index);
            if (target < 0 || (done != null && !old.Knows(key))) return;
            // 新分支重新生成早期原报。沿用仍成立的选择，已经有更早的待续点时不得越过它。
            var view = new WinterSession(_pack,next with {
                Finished = next.Finished.Remove(old), Revisit = next.Revisit.Remove(old),
                Active = new Chapter(role,At(_pack.Person(role).Start))
            });
            var stop = book[keep];
            while (view.Active is {} part && part.Index <= keep)
            {
                view.AdvanceTo(stop.When);
                var keyNow = view.Active!.Pending;
                if (keyNow == stop.Id || keyNow == null) break;
                var choice = Choice(old,keyNow);
                if (choice=="" || !view.Answer(keyNow,choice).Accepted) break;
            }
            var restart = view.Active!;
            // 被裁掉的后半篇不放进新档，只保留受影响的约定。续办结果仍相容时不打断另一人。
            bool appointment=old.PriorMeeting ||
                role==Role.Mathilde && Choice(old,"afternoon")=="walk" &&
                    Choice(next.Finished.FirstOrDefault(c=>c.Role==Role.Celestin),"return")=="door" ||
                role==Role.Celestin && Choice(old,"return")=="door" &&
                    Choice(next.Finished.FirstOrDefault(c=>c.Role==Role.Mathilde),"afternoon")=="walk";
            next = next with { Finished = next.Finished.Remove(old), Revisit = next.Revisit.Remove(old).Add(
                restart with { ReviewedAt=restart.Minute, Speed=old.Speed, Pending=null,PriorMeeting=appointment }) };
        }
        // 只改分支中没有成交的报价。按当时纸封和账面重建，不能拿周末余额填早上的台词。
        void UpdateQuote(Role who,params string[] keys)
        {
            var copy=next.Finished.Concat(next.Revisit).SingleOrDefault(c=>c.Role==who);
            if(copy==null)return;
            var history=copy.Orders.ToBuilder();
            for(int i=0;i<history.Count;i++)
            {
                var order=history[i];
                if(!keys.Contains(order.Scene) || order.Record is not {} note)continue;
                var then=copy with {Minute=order.At,Orders=copy.Orders.Take(i).ToImmutableArray()};
                var body=WinterReading.Text(_pack[order.Scene].Text,new WinterFacts(_pack,next,then));
                history[i]=order with {Record=note with {Text=body}};
            }
            var revised=copy with {Orders=history.ToImmutable()};
            next=next.Finished.Contains(copy)?next with {Finished=next.Finished.Replace(copy,revised)}:
                next with {Revisit=next.Revisit.Replace(copy,revised)};
        }
        var office = next.Finished.Concat(next.Revisit).FirstOrDefault(x => x.Role == Role.Ilena);
        // 只对比下游实际使用的事实。赊账只进入回顾，不能让仍有效的证词与回访失效。
        if (chapter.Role == Role.Oswin && prior != null)
        {
            var before = new WinterFacts(_pack, _save, prior);
            var after = new WinterFacts(_pack, next, chapter);
            static object Mandate(WinterFacts f) => (f.Working, f.Is("yard","deputy"), f.FundDay,
                f.Market.ArrivalDay, f.Market.AuditBoost, f.Crown.Inspector, f.Seal, f.Crown.Vote);
            static object Register(WinterFacts f) => (f.Working, f.Market.Workdays, f.Market.Wages, f.Market.Food,
                f.Market.ShortHomes, f.Market.Deficit, f.Roll);
            if (!Mandate(before).Equals(Mandate(after))) Require(Role.Ilena, "prepare");
            else if (Changed("courier") || office!=null && Choice(office,"travel") is "rush" or "loan" &&
                (before.Mode!=after.Mode || before.Payments.Rate!=after.Payments.Rate))
                Require(Role.Ilena,"travel");
            // 即使最终同为否决，十二月一日开会时也可能是「已否决」或「尚待表决」。
            // 这会改变会议据以决定的材料。回到会议前重制上月原报，不回退十一月的调卷。
            if(office!=null && (Changed("agenda","seal","vote","deal") || before.Crown.Vote!=after.Crown.Vote))
            {
                string Known(WinterSave frame)
                {
                    var atMeeting=new WinterFacts(_pack,frame,new Chapter(Role.Ilena,At(1201)));
                    return atMeeting.Crown.Vote;
                }
                if(Known(_save with {Finished=_save.Finished.Add(prior)})!=Known(next))
                    Require(Role.Ilena,"plan");
            }
            if (!Register(before).Equals(Register(after)))
            {
                Require(Role.Karla,"visit");
                if(office?.Knows("_workers")==true) Require(Role.Ilena,"response");
            }
            if((before.Mode!=after.Mode || before.Payments.Rate!=after.Payments.Rate) && Choice(office,"travel") is "post" or "skip")
                UpdateQuote(Role.Ilena,"travel");
            if (before.Market.Food != after.Market.Food)
            {
                var week=next.Finished.Concat(next.Revisit).SingleOrDefault(c=>c.Role==Role.Mathilde);
                if(Choice(week,"treat")=="pastry" && Math.Round(before.Market.Food/3,2)!=Math.Round(after.Market.Food/3,2))
                {
                    // 实付变了，个人余额和下周能否去上课都须在同一天的选择里重新核对。
                    Require(Role.Mathilde,"errand");
                }
                else UpdateQuote(Role.Mathilde,"errand","treat");
            }
        }
        if (chapter.Role == Role.Karla && office?.Knows("_workers") == true && (Choice(chapter,"release") != "sign" || Changed("testimony") && _save.Origin==2))
            Require(Role.Ilena, "response");
        if (chapter.Role == Role.Celestin && office?.Knows("_petition") == true && Choice(chapter,"file") != "submit")
            Require(Role.Ilena, "response");
        // 只有相遇构成了约定，才影响既有关系。首次从空白补充生活不倒推另一方失约。
        if (chapter.Role==Role.Celestin && (met||Choice(prior,"return")=="door") && Choice(chapter,"return")!="door" &&
            Choice(next.Finished.FirstOrDefault(c=>c.Role==Role.Mathilde),"afternoon")=="walk")
            Require(Role.Mathilde,"afternoon");
        if (chapter.Role==Role.Mathilde && (met||Choice(prior,"afternoon")=="walk") && Choice(chapter,"afternoon")!="walk" &&
            Choice(next.Finished.FirstOrDefault(c=>c.Role==Role.Celestin),"return")=="door")
            Require(Role.Celestin,"return");
        _save = next;
    }

    public Ending LastEnding()
    {
        var c = _save.Finished[^1];
        return new(c.FinalTitle,c.FinalText);
    }

    public Ending Chorus()
    {
        if (!Complete) throw new InvalidOperationException("这一份历史的五人经历还未齐备。");
        var f = Facts(_save.Finished.Single(x => x.Role == Role.Ilena));
        return WinterReading.Chorus(f);
    }

    public IReadOnlyList<(string Key, string Title)> Bookmarks(Role role)
    {
        string[] keys = role switch
        {
            Role.Oswin => ["priority","franchise","study","yard","coal","tax","taxSupport","shift","budgetPlan","interest","agenda","deal","courier","vote","vote2","seal","seal2","reviewVote","reviewSeal"],
            Role.Ilena => ["petition","travel","plan","probe","response"],
            Role.Karla => ["visit","argument","print","testimony","release"],
            Role.Celestin => ["retainer","consent","secondDesk","return"],
            _ => ["errand","afternoon","dance","weekbook","freeHour"]
        };
        var c = _save.Finished.Single(x => x.Role == role);
        return keys.Where(c.Knows).Select(s => (s,_pack[s].Title)).ToArray();
    }
}
