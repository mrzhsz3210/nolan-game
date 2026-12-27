using Nolan.Core.Winter;
using Nolan.Persistence;
using static Nolan.Core.Winter.Role;

internal static partial class HearingChecks
{
    public static void CityTable()
    {
        string early="accord list finish";
        var hold=Do(Petition(Oswin,new(Promised:true),"house"),"seal sign first second contest guard finish reserve keep finish consult");
        Check(hold.DueToday && hold.FinalDay==35,"欠件日应先接旧案");
        Reject(()=>hold.LocalAct("白榆:ask",9));
        var after=hold.Act("honor").LocalAct("白榆:ask",9);
        Check(!after.DueToday && after.CityTable().Board.Receipts.Any(p=>p.Day==35 && p.Id=="ask"),"交涉被提前或拖后");
        foreach(int style in new[]{0,1,2})
        {
            var first=Do(Petition(Oswin,new(Style:style),"house"),"seal sign first");
            Reject(()=>first.CityTable());Reject(()=>first.LocalAct("白榆:envoy"));
            var both=first.Act("second");
            var zero=both.CityTable();
            Check(zero.Board is {Active:true,Day:0} && zero.Board.Cities.Length==20 &&
                zero.Board.Oswin+zero.Board.Ilena+zero.Board.Neutral==20,"争夺未按时启用");
            var cost=zero.Board.Cities.Single(t=>t.Name=="白榆").Moves.Single(m=>m.Id=="envoy").Cost;
            Reject(()=>both.Entrust(Ilena).LocalAct("白榆:envoy"));
            Reject(()=>both.LocalAct("白榆:kept"));
            var agent=both.LocalAct("白榆:envoy",17);
            var z=agent.CityTable();
            Check(z.OswinSpent==cost && z.Board.Points==20-cost && agent.Cabinet().Points==both.Cabinet().Points-cost,
                "御前代表重复领取另一份政治点");
            Reject(()=>agent.LocalAct("白榆:envoy"));Reject(()=>agent.LocalAct("terms"));
            var withdrawn=Do(agent,early);
            var now=withdrawn.CityTable();
            Check(withdrawn.WaitingForTerms && now.Board.Day==2 && !now.Board.Active && now.OswinSpent==cost,"撤令与争夺不同步");
            Reject(()=>withdrawn.Act("report"));Reject(()=>withdrawn.LocalAct("白榆:envoy"));
            var pact=withdrawn.LocalAct("terms");
            var accord=pact.CityTable();
            Check(!pact.WaitingForTerms && accord.Signed && accord.Closed &&
                pact.Cabinet().Points+accord.Paid==withdrawn.Cabinet().Points && pact.Cabinet().Ruptured,"协议未收口");
            Reject(()=>pact.LocalAct("terms"));Reject(()=>pact.Reconsider());
            var legal=Do(pact,"report transfer investigate publish propose vote budget claim");
            Check(legal.CityTable().Board.Day==2 && legal.CityTable().OswinSpent==cost+accord.Paid &&
                legal.Cabinet().Paid==2000 && legal.Succession().Frozen!=null,"争夺结束后重扣或不再结算法定程序");
            Reject(()=>UpTo(legal.EnterAs(Karla),14).CityTable());
            var fresh=Do(Petition(Oswin,new(Mandate:2,Deferral:false,Style:style),"house"),"seal sign first second");
            Check(!fresh.CityTable().Board.IlenaHasOffice,"撤令失权");
        }
    }

    public static void Shortage(WinterSaves saves)
    {
        HearingPath Arrange(int style)
        {
            var first=Do(Petition(Oswin,new(Style:style),"house"),"seal sign first second");
            var towns=first.CityTable().Board.Cities;
            foreach(var town in towns)first=first.LocalAct(town.Name+":draw");
            foreach(var town in towns.Where(t=>t.Name is not ("白榆" or "洛维恩" or "希尔施富特" or "叙德代希" or "基弗瑙")))
                first=first.LocalAct(town.Name+":envoy");
            var pending=Do(first,"contest guard finish judicial").Entrust(Oswin).LocalAct("基弗瑙:draw");
            return Do(pending,"recuse finish").Entrust(Oswin);
        }
        // 完整听证到第二十八日才撤令。正常档此时已失去城数优势，所余两点只够提要求。
        var standard=Arrange(1);
        Check(standard.FinalDay==28 && standard.CityTable().Board.Points==2 &&
            standard.CityTable().Choices.Select(c=>c.Id).SequenceEqual(["ask"]),"城市态度未进入交接报价");
        Reject(()=>standard.LocalAct("terms"));
        var blank=saves.Proceedings(WinterSaves.NewKey()).Create(Oswin,new(Style:0));
        var agreed=Arrange(0).LocalAct("terms");
        var previous=Do(agreed,"report transfer investigate publish propose vote budget claim").Entrust(Oswin).RecordTransfer();
        var retry=previous.Entrust(Ilena).Reconsider().LocalAct("基弗瑙:local").CityDay(10).LocalAct("基弗瑙:local")
            .CityDay(20).LocalAct("基弗瑙:local");
        var before=blank.Update(retry);
        Reject(()=>before.PoliticalDecision("restore"));
        var blocked=before.Update(retry.CityDay(retry.FinalDay).ConcludeCities());
        var problem=blocked.Live.CityTable();
        Check(problem.MustRestoreOriginal && problem.NeedsReview && problem.Review[0].Contains("第 10 日"),
            "前因没有追到调令失效之前，实为 "+problem.Title+" "+problem.Detail);
        Reject(()=>blocked.Live.LocalAct("restore"));
        Reject(()=>blocked.PoliticalDecision("accept"));
        saves.StoreProceedings(blocked);
        var read=saves.Proceedings(blocked.World);
        var restore=read.PoliticalDecision("restore");
        Check(restore.Books.Length==1 && restore.Live.Viewer==Oswin && restore.Live.Campaign.Response==null &&
            restore.Live.CityTable().Signed && previous.Cabinet().Points==restore.Live.Cabinet().Points,"撤回时原件丢失");
        saves.StoreProceedings(restore);
        Check(saves.Proceedings(read.World).Live.CityTable().Signed,"恢复后旧卷未能读回");
        var branch=read.PoliticalDecision("branch");
        saves.StoreProceedings(branch);
        var written=saves.Proceedings(read.World);
        Check(written.Books.Length==2 && written.Live.Viewer==Ilena && written.Live.NeedsOwnSignature &&
            written.Live.CityTable() is {ForkDay:10,Paid:0} && written.Choose(1).Live.CityTable().Signed &&
            written.Live.Cabinet().Paid==previous.Cabinet().Paid,"另开时错记签约、移交或赔偿");
    }

    public static void Countermand(WinterSaves saves)
    {
        var blank=saves.Proceedings(WinterSaves.NewKey()).Create(Oswin,new());
        var origin=Do(Petition(Oswin,new(),"house"),"seal sign first second").LocalAct("白榆:envoy",10);
        var stopped=Do(origin,"accord list finish");
        var legal=Do(stopped.LocalAct("terms"),"report transfer investigate publish propose vote budget claim");
        Reject(()=>legal.Reconsider());
        var done=legal.RecordTransfer().Entrust(Ilena);
        var library=blank.Update(done);
        var retry=library.Update(done.Reconsider());
        Check(retry.Live.CityTable().Board.Day==0 && retry.Live.CityTable().Viewer==Ilena &&
            retry.Live.CityTable().OswinSpent==origin.CityTable().OswinSpent,"行动没有从同一时刻重新演算");
        Reject(()=>retry.Live.Succession());Reject(()=>retry.Live.LocalAct("terms"));
        Reject(()=>retry.Live.Entrust(Oswin));Reject(()=>retry.Live.EnterAs(Karla));
        var turn=retry.Live.CityDay(1).LocalAct("白榆:local",11);
        Check(turn.CityTable().Board.Cities.Single(t=>t.Name=="白榆").Lead=="Ilena","共同任务错误套用上一篇的结果");
        var waiting=retry.Update(turn.CityDay(2).ConcludeCities());
        var obey=waiting.PoliticalDecision("accept");
        Check(obey.Books.Length==1 && obey.Live.CityTable().Signed && obey.Live.Succession().By==SignaturePath.Settlement &&
            obey.Live.Cabinet().Paid==2000 && obey.Live.Cabinet().Points==done.Cabinet().Points,"沿约重复付费");
        var pending=waiting.PoliticalDecision("refuse");
        Check(pending.Live.CityTable().NeedsReview && pending.Books.Length==1,"没有在冲突点等待");
        saves.StoreProceedings(pending);
        saves.KeepPaper(pending);
        var read=saves.Proceedings(pending.World);
        Check(read.Live.CityTable().NeedsReview,"拒绝前手存不再询问");
        Check(read.PoliticalDecision("keep").Live.CityTable().Signed,"撤消改选不再沿约");
        var revised=read.PoliticalDecision("branch");
        saves.StoreProceedings(revised);
        var past=saves.Proceedings(revised.World);
        Check(past.Current==2 && past.Live.Parent==1 && past.Live.Viewer==Ilena &&
            past.Live.CityTable() is {Signed:false,Forked:true,MustReplay:true} &&
            past.Live.Succession().By==SignaturePath.Delegated && past.Live.Cabinet().Paid==2000 &&
            past.Live.Paper==done.Paper && past.Live.Cabinet().SealAt==done.Cabinet().SealAt,"分卷不相容");
        var old=past.Choose(1).Live;
        Check(old.CityTable().Signed && !old.ReplayingCities && past.Live.Cabinet().Points-old.Cabinet().Points==old.CityTable().Paid &&
            old.Succession().By==SignaturePath.Settlement,"新卷夹带旧约或旧卷被改");
        Reject(()=>past.Live.RecordTransfer());
        var fixedRoll=past.Update(past.Live.Entrust(Oswin).RecordTransfer());
        Check(fixedRoll.Live.Succession().By==SignaturePath.Settlement,"本人补办仍未生效");
        var negotiated=waiting.PoliticalDecision("counter").PoliticalDecision("branch");
        Check(negotiated.Live.CityTable().Compatible && negotiated.Live.Succession().By==SignaturePath.Settlement,"误伤保留旧制的相容经历");
        var mark=saves.ReturnToPaper(past);
        Check(mark.Live.CityTable().NeedsReview && mark.Books.Length==3,"改选前的存档不可重走");
        Reject(()=>past.Update(past.Live with{Campaign=default!}));
        Reject(()=>past.Update(past.Live with{Campaign=origin.Campaign}));
    }
}
