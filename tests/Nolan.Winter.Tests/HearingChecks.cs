using Nolan.Core.Winter;
using Nolan.Core.Winter.Economy;
using Nolan.Core.Winter.Politics;
using Nolan.Persistence;
using static Nolan.Core.Winter.Role;

internal static partial class HearingChecks
{
    private static void Check(bool test,string reason)
    {
        if(!test)throw new InvalidDataException(reason);
    }
    private static void Reject(Action attempt)
    {
        try { attempt(); }
        catch(Exception e) when(e is InvalidOperationException or InvalidDataException or ArgumentException){return;}
        throw new InvalidOperationException("本应在权限、程序或档案检查中被阻止。");
    }
    private static HearingPath UpTo(HearingPath chapter,int phase)
    {
        Check(chapter.Phase<=phase,"重走不得倒拨时间");
        while(chapter.Phase<phase)chapter=chapter.Step();
        return chapter;
    }
    private static HearingPath Do(HearingPath file,string order)
    {
        foreach(string id in order.Split(' ',StringSplitOptions.RemoveEmptyEntries))
        {
            if(file.WaitingForTerms)file=file.Entrust(Oswin).LocalAct("terms");
            var who=file.Cabinet().RequiredRole(id);
            if(who!="Either" && who!=file.Viewer.ToString())
            {
                Reject(()=>file.Act(id));
                file=file.Entrust(Enum.Parse<Role>(who));
            }
            file=file.Act(id);
        }
        return file;
    }
    private static HearingPath Petition(Role viewer,HearingConditions opt,string choice)
        => UpTo(UpTo(new HearingPath(opt,viewer).Prepare(true,false),5).Sign(choice),14);

    public static void Floor(WinterPack pack)
    {
        string[] ids=("petition first second private corridor bills paper fold ballot invoke object ruling read announce "+
            "received court reply draft signed one terms1 terms2 terms3 terms4 final authority public receipt worker visitor "+
            "sister separation compromise").Split(' ');
        var articles=pack.Book.Proceedings;
        Check(ids.All(n=>articles.ContainsKey(n) && articles[n].Text.Length>40 && articles[n].Reply!=""),"听证稿缺页");
        foreach(string id in new[]{"petition","first","second","private","corridor","bills","paper","fold"})
            Check(!articles[id].Text.Contains("平票") && !articles[id].Text.Contains("援例"),"提前剧透");
        foreach(Role role in Enum.GetValues<Role>())
        foreach(string roster in new[]{"full","absent","vacant","retired","away","mixed"})
        foreach(string answer in new[]{"house","court"})
        {
            var file=new HearingPath(new(roster),role);
            Reject(()=>file.Step());
            file=file.SpeedTo(12).Prepare(false,true).Step();
            Check(file.OnFloor && file.Hearing().Daily==(role>=Celestin) && file.Hearing().Sitting==1,"会期");
            Reject(()=>file.SpeedTo(12));
            Reject(()=>file.Prepare(true,false));
            file=UpTo(file,3);
            Check(!file.OnFloor && file.Hearing().Locked && file.Hearing().KnowsPrivate==(role<=Ilena),"休会私谈");
            file=UpTo(file,5);
            Check(file.CanSign && file.Hearing().Pending && file.Hearing().Opinion=="" && file.Hearing(true).Court==0,"待交");
            Reject(()=>file.Sign(answer,false));Reject(()=>file.Step());Reject(()=>file.Act("seal"));
            file=file.Sign(answer);
            Reject(()=>file.Sign(answer));Reject(()=>file.Entrust(Oswin));
            Check(file.Paper is {Author:Celestin,Read:null,Proclaimed:null} p && p.Signed==new DateTime(1035,11,6,9,25,0)
                && p.FirstIn==role && file.Hearing(true).Opinion=="" && file.Hearing().Opinion==(role==Celestin?answer:""),"密封");
            file=file.Step();
            var seats=file.Hearing(true);
            Check(seats.Court==seats.House && seats.House>0 && seats.Quorum && seats.Seats.Length==46 &&
                (roster!="full" || seats.Court==23 && seats.Present==46),"未按实际名册唱票");
            file=UpTo(file,10);
            Check(file.Hearing(true) is {Invoked:true,Objected:true,Ruled:true,Opinion:"",CourtWin:null},"旧例");
            file=file.Step();
            Check(file.Hearing(true).Opinion==answer && !file.Sealed && file.Paper?.Read==ElmHearing.At(11),"刚宣读");
            file=file.Step();
            var count=file.Hearing(true);
            Check(file.Sealed && !file.Informed && count.CourtWin==(answer=="court") &&
                count.FinalCourt+count.FinalHouse==count.Present-count.Abstain+1 && !count.Received,"公布");
            if(role==Oswin)Check(file.Hearing().CourtWin==null && file.Hearing().Opinion=="","场外抢先知情");
            Reject(()=>file.Cabinet());Reject(()=>file.Declarations());
            file=file.Step();
            Check(file.Informed && file.Hearing().CourtWin==(answer=="court") && file.Hearing().Received && !file.Hearing().Daily,"正式送达");
            file=file.Step();
            Check(file.Attended.SequenceEqual([role]),"已阅篇目");
            if(file.IsFamily){Reject(()=>file.Cabinet());Reject(()=>file.Entrust(Oswin));}
            else Check(file.Cabinet().Stage==(answer=="court"?"court":"reply"),"散会后御前议程");
            var again=UpTo(file.EnterAs(Ilena),5);
            Check(!again.CanSign && again.Hearing().Opinion=="","重走时提前读到书面意见");
            Check(UpTo(again,14).Paper==file.Paper,"重复计票");
        }
    }

    public static void Routes()
    {
        const string full="contest guard finish reserve keep finish consult pledge deliver finish stand private finish remove";
        foreach(int mandate in new[]{0,1,2})
        foreach(bool reverse in new[]{false,true})
        {
            var filed=Petition(Ilena,new(Mandate:mandate,Reverse:reverse,Risk:true),"house");
            Reject(()=>filed.Act("seal"));
            var signed=Do(filed,"seal sign first");
            var a=signed.Cabinet();
            Check(!a.Ruptured && !a.Frozen && a.Signed && a.SealAt.HasValue==reverse,"提前接管");
            var emergency=Do(signed,"second");
            var b=emergency.Cabinet();
            Check(b.Ruptured && b.Frozen && b.CrisisSlots==1 && b.TakeoverAt==Math.Max(b.DemandAt!.Value,b.SealAt!.Value),"后来的一件");
            string local=new[]{"chair","cabinet","local"}[mandate],limit=new[]{"report","statute","preserve"}[mandate];
            var taken=Do(emergency,local+" "+full+" "+limit);
            var c=taken.Cabinet();
            Check(c.Settled && c.Ruptured && c.PowerStruggle && c.LostPower==(mandate==2) && c.PrimaryDays==b.PrimaryDays &&
                c.SecondaryDays==b.SecondaryDays && c.OriginalCosts==b.OriginalCosts && c.RailwayDays>b.RailwayDays &&
                c.Production>0 && c.Salaries>0 && c.CrisisCosts>0 && !c.FamilyConsent && c.CityDelivered && c.CityCosts==2,"冲突期间");
            var backed=Do(taken,"transfer investigate publish propose vote budget");
            var resolved=Do(backed,"claim");
            Check(resolved.Cabinet().Paid==2000 && resolved.Cabinet().Closed && Do(backed,"wait").Cabinet().Paid==0,"签领");
            var hand=resolved.Succession();
            Check(hand.By==SignaturePath.Pressured && (hand.Prior==PreviousPower.Withdrawn)==(mandate==2),"尾声之前");
            var inherited=WinterTransfer.Read(hand,WinterTransfer.Time(21));
            Check(inherited.LostEarlier==(mandate==2) && inherited.HandedOver,"既往失权");
            var person=UpTo(resolved.EnterAs(Mathilde),14);
            Check(!person.Declarations().Published && person.Declarations(true).Cities.Single(x=>x.Name=="白榆").Transfer==ElmStance.Support,
                "家属当日晚间预知回函，或其后丢失");
            Reject(()=>person.Act("transfer"));Reject(()=>person.Entrust(Ilena));Reject(()=>person.Revisit("visit"));
            var own=UpTo(UpTo(person.EnterAs(Celestin),5).Sign("house"),14).Revisit("visit");
            Reject(()=>own.Revisit("letter"));
            var done=UpTo(own.EnterAs(Oswin),14);
            Check(done.Paper==resolved.Paper && done.Decisions.SequenceEqual(resolved.Decisions) && done.Cabinet().Cash==resolved.Cabinet().Cash &&
                done.Attended.Length==4 && done.Visit=="visit","各篇重复办理或丢失回访");
        }
        foreach(string entry in new[]{"file","direct","permit","seal sign first second accord list finish report"})
        {
            var original=Petition(Oswin,new(Delegated:true),entry=="file"?"court":"house");
            if(entry=="file")Reject(()=>original.Act("seal"));
            var written=Do(original,entry+" transfer investigate publish propose vote defer");
            var now=written.Cabinet();
            Check(now is {Transferred:true,Investigated:true,PublicFindings:true,BillPassed:true,Budgeted:false,Paid:0} &&
                now.Ruptured==entry.StartsWith("seal",StringComparison.Ordinal) && !now.CityBroken && !written.Declarations().Published,
                "暂缓拨款与立法、调查混淆");
            Check(written.Succession().By==SignaturePath.Delegated,"续办误领奖励");
            Reject(()=>written.Act("budget"));
        }
    }

    public static void Paper(WinterSaves storage,string isolatedDirectory)
    {
        string world=WinterSaves.NewKey();
        var shelf=storage.Proceedings(world).Create(Karla,new("retired"));
        var pending=UpTo(shelf.Live.Prepare(false,true),5);
        shelf=shelf.Update(pending);
        storage.StoreProceedings(shelf);storage.KeepPaper(shelf);
        var signed=shelf.Update(pending.Sign("house"));
        storage.StoreProceedings(signed);
        var loaded=storage.Proceedings(world);
        Check(loaded.Live is {Phase:6,CanSign:false,Publish:true,Explained:false,Paper.Read:null} &&
            loaded.Live.Hearing().Opinion=="" && loaded.Live.Hearing(true).Opinion=="","签后手存不能提前揭示");
        var restored=storage.ReturnToPaper(loaded);
        Check(restored.Live.CanSign && restored.Live.Paper==null && restored.Live.Parent==1 && restored.Books.Length==2,"待签时恢复仍待答");
        restored=restored.Update(restored.Live.Sign("court"));
        Check(restored.Live.Paper?.Opinion=="court" && loaded.Live.Paper?.Opinion=="house","旧意见被改写");
        storage.KeepPaper(loaded);
        var continued=storage.ReturnToPaper(restored);
        Check(continued.Live.Paper==signed.Live.Paper && continued.Live.Hearing(true).Opinion=="","已签未读恢复");
        Reject(()=>continued.Update(pending));Reject(()=>continued.Update(pending.Sign("court")));
        Reject(()=>continued.Update(continued.Live with{Publish=false}));
        Reject(()=>continued.Update(continued.Live with{Decisions=["permit"]}));
        Reject(()=>continued.Update(continued.Live with{Phase=12}));
        var house=UpTo(continued.Live,14);
        continued=continued.Update(house);
        Reject(()=>continued.Update(house with{Paper=house.Paper! with{Court=123}}));
        var replay=continued.Fork();
        Check(replay.Live is {Phase:5,Parent:3,CanSign:true,Viewer:Karla,Paper:null},"从首次提交前重玩");
        var impersonator=continued.Update(house.EnterAs(Oswin));
        Reject(()=>impersonator.Fork());Reject(()=>impersonator.Fork("court"));
        var faced=UpTo(house.EnterAs(Oswin),14);
        var original=Do(faced,"permit transfer investigate limit propose vote budget claim");
        var done=continued.Update(original);
        var visitor=UpTo(original.EnterAs(Celestin),5);
        Reject(()=>visitor.Sign("court"));
        var copy=done.Update(visitor).Fork("court");
        Check(copy.Live is {Phase:6,Parent:3,Paper.FirstIn:Celestin,Paper.Opinion:"court"} && copy.Live.Decisions.Length==0 &&
            copy.Live.Attended.Length==0 && copy.Books[2].Decisions.SequenceEqual(original.Decisions) &&
            copy.Books[2].Paper==original.Paper && copy.Books[2].Paper?.Proclaimed!=null,"改票应使后果另起");
        copy=copy.Update(UpTo(copy.Live,14).Revisit("letter"));
        storage.StoreProceedings(copy);
        var final=storage.Proceedings(world);
        Check(final.Current==4 && final.Live.Visit=="letter" && final.Live.Hearing().CourtWin==true &&
            storage.Proceedings(world,true).Live.Phase==6,"恢复右卷，左卷尚在");
        Reject(()=>storage.Proceedings(world+"/x"));
        Reject(()=>storage.StoreProceedings(final with{Current=6}));
        Reject(()=>final.RestoreMark(new(final.Edition,"wrong",1,final.Live)));
        Reject(()=>final.Update(final.Live with{Attended=[]}));
        Check(!storage.HasPaper(WinterSaves.NewKey()),"世界手存串卷");
        var file=Path.Combine(isolatedDirectory,"paper-case-"+world+".json");
        Check(File.Exists(file) && Path.GetFileName(Path.GetDirectoryName(isolatedDirectory))=="slices","检查目录未隔离");
        File.WriteAllText(file,"{");
        Reject(()=>storage.Proceedings(world));
        storage.StoreProceedings(storage.Proceedings(world,true));
        Check(storage.Proceedings(world).Live.Phase==6 && File.Exists(file+".bak") &&
            Directory.GetFiles(isolatedDirectory,"paper-case-"+world+".json.*.damaged").Length==1,"坏卷与上一份副本须保留");
    }
}
