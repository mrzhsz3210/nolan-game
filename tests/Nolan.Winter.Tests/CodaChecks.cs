using Nolan.Core.Winter;
using Nolan.Persistence;
using static Nolan.Core.Winter.Role;

internal static partial class HearingChecks
{
    public static void LateNews(WinterSession story,WinterSaves vault)
    {
        var save=story.Capture();
        var chapter=HearingArchive.Empty(save.Edition,save.Id);
        var closed=Do(Petition(Oswin,new(),"house"),"permit transfer investigate publish propose vote budget claim");
        var source=chapter.Create(Oswin,closed.Conditions).Update(closed);
        var first=closed.Entrust(Oswin);
        var open=first with{Campaign=first.Campaign with{Offered=false}};
        var once=source.Update(open);
        Reject(()=>once.Update(first));Reject(()=>once.Update(open with{Campaign=open.Campaign with{Offered=true}}));
        Reject(()=>first.RecordAccession());
        var signs=once.Update(open.RecordTransfer());
        var end=signs.Live.Entrust(Ilena).RecordAccession();
        var both=signs.Update(end);
        Reject(()=>both.Update(signs.Live));
        vault.StoreProceedings(both);
        var actual=vault.Proceedings(save.Id);
        Check(story.Later(actual) is {PersonalIlena:true,PersonalOswin:true} &&
            story.Later(source) is {PersonalIlena:false,PersonalOswin:false},"把起草或另篇交接当作本人经历");
        var visitor=actual.Update(actual.Live.EnterAs(Mathilde));
        Check(story.Later(visitor)!.Source==story.Later(actual)!.Source,"重读先前听证使已生效的交接消失");
        var old=story.Postscript(actual);
        Check(old.Length==6 && old.Count(p=>p.Date.Contains("维萨尔家"))==1 && old.Count(p=>p.Text.Contains("结婚吗"))==1,
            "共同终章错排或后日谈有两个");
        var child=story.Fork(WinterSaves.NewKey(),"换一份历史","");
        Reject(()=>child.Postscript(actual));
        Check(story.Capture()==save && child.Later() is {PersonalOswin:false,PersonalIlena:false},"查阅倒改进度");
        foreach(bool late in new[]{false,true})
        {
            var life=LaterYears.Trial(late:late);
            long start=life.Effective;
            Reject(()=>WinterNews.At(life,start-1));
            var midnight=WinterTransfer.Midnight;
            var notice=WinterNews.At(life,midnight+22*60);
            Check(notice.Knows(Oswin)&&notice.Knows(Ilena)&&notice.Arrived(Karla)&&notice.CanRead(Karla)==null &&
                !notice.Arrived(Celestin)&&!notice.Knows(Mathilde),"把收报当成亲眼看过");
            var normal=WinterNews.At(life,midnight+22*60+15);
            var later=WinterNews.At(life,midnight+22*60+15,true);
            Check(normal.CanRead(Karla)=="karlaNews" && later.CanRead(Karla)==null && later.Works==normal.Works,"错过号外推迟国事");
            var office=WinterNews.At(life,midnight+1440+600,true);
            Check(office.CanRead(Celestin)=="celestinNews" && !office.Knows(Karla),"次日事务所");
            var final=WinterNews.At(life,start+4*1440,true);
            var guest=WinterNews.At(life,start+4*1440,true,true);
            Check(final.Messages.All(n=>n.Arrived>=start && n.Arrived<=n.Learned && final.Knows(n.Who)) &&
                final.CanRead(Karla)=="karlaLate" && guest.Cameo && !final.Cameo &&
                guest.Works==final.Works && guest.Messages.SequenceEqual(final.Messages) && guest.PolicyMinutes==0,
                "路过时获利或消息未到");
            Check(WinterNews.At(life,start).Works.Percent==40 && final.Works.Percent>40 &&
                WinterNews.At(life,start+51*1440).Works is {Supplement:0,Open:true},"旧合同与追加款混淆");
            Check(!WinterNews.Eligibility(life,0).Common && WinterNews.Eligibility(life,1) is {Common:true,TrueEnding:false}
                && WinterNews.Eligibility(life,2).TrueEnding && !WinterNews.Eligibility(LaterYears.Trial(lost:true),2).TrueEnding,
                "共同终章和真结局混淆");
            Check(life.Letter=="visit" && (life with{JointWork=false}).Letter=="post" &&
                (life with{Broken=true}).Letter=="apart" && WinterNews.Eligibility(life with{Broken=true},2).TrueEnding,"往来改写个人主线");
        }
    }
}
