using static Nolan.Core.Winter.WinterTime;

namespace Nolan.Core.Winter;

public sealed record CareerEntry(int Minute,string Heading,string Origin,string Body,Reading? Original=null);
public sealed record CareerPage(Role Who,int First,int Last,string Title,CareerEntry[] Notes);

public sealed partial class WinterSession
{
    /// <summary>从本份完成记录摘出原件、交付过的报告和结尾。后来的改选不能倒填正文。</summary>
    public CareerPage? Career(Role role)
    {
        var c=_save.Finished.SingleOrDefault(p=>p.Role==role);
        if(c==null)return null;
        var person=_pack.Person(role);
        var (title,keys)=role switch {
            Role.Oswin=>("从开年敕令到年末拨款","decree priority bank earlyBank reform study yard coal tax taxVote vote vote2 reviewVote seal seal2 reviewSeal"),
            Role.Ilena=>("从一份授权到一笔实收","waitSeal chair prepare petition travel copies plan expedite probe correction response refer"),
            Role.Karla=>("稿纸上的工钱","visit argument print network testimony release"),
            Role.Celestin=>("交到谁手里","diary retainer proof consent file alternate secondDesk aftercare return homecoming"),
            _=>("两周的工钱与闲暇","knock errand shop records invitation afternoon treat dance weekbook keys freeHour newYear")
        };
        var notes=new List<CareerEntry>();
        int start=At(person.Start);
        notes.Add(new(start,"接手以前",person.Position,person.Past));
        var wanted=keys.Split(' ').ToHashSet();
        foreach(var order in c.Orders)
        {
            if(order.Record is not {} doc || WinterReading.Offstage(order.Scene) || !wanted.Contains(order.Scene))continue;
            notes.Add(new(doc.When,doc.Title,doc.Source,doc.Decision+"\n\n"+doc.Receipt,doc));
        }
        foreach(var report in c.Reports.Take(c.DeliveredReports))
        {
            if(!(report.Annual || report.Addendum || role==Role.Oswin && Date(report.At).Month==11))continue;
            notes.Add(new(report.At,report.Heading,report.Annual?"本篇年报":report.Addendum?"迟到的补报":"当期原报",report.Text));
        }
        notes.Add(new(c.Minute,c.FinalTitle,"本篇尾声",c.FinalText));
        return new(role,start,c.Minute,title,notes.OrderBy(p=>p.Minute).ToArray());
    }
}
