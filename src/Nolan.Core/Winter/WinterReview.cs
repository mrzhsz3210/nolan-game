using System.Collections.Immutable;
using static Nolan.Core.Winter.WinterTime;

namespace Nolan.Core.Winter;

/// <summary>按当天零时截取已经封卷的两本账。领取、临时安置和漏列证据始终分开。</summary>
public sealed record ReliefDay(int Minute, bool Verified, int Listed, int Delivered, int Extra, int Today,
    int Lodging, bool Cargo, decimal Grant, decimal AtCity, decimal Distributed, decimal Owed, string Status)
{
    public decimal Remainder => AtCity-Distributed;
}
public sealed record ReliefReview(string World, string Name, int Group, ImmutableArray<ReliefDay> Days,
    string Account, string Conclusion, string Route, Role Person, string ReturnTo,
    string EndingId, StreetEnding Street);

public sealed partial class WinterSession
{
    /// <summary>玩家在封卷后从另一个视角补完的材料。绝不把它混进归档时的收讫簿。</summary>
    public string AdditionalMaterial()
    {
        if(Active!=null || _save.Finished.FirstOrDefault(x=>x.Role==Role.Ilena) is not {} c)return "";
        var f=Facts(c);
        return (f.Workers && !c.Knows("_workers"),f.Client && !c.Knows("_petition")) switch
        {
            (true,true)=>"证词和委托",(true,false)=>"工人证词",(false,true)=>"补登委托",_=>""
        };
    }
    /// <summary>仅在篇间回看，沿用当时真正送达的证词及委托。重算不触发决定、付账、通知或结局登记。</summary>
    public ReliefReview? ReviewAid()
    {
        if(Active!=null || _save.Finished.FirstOrDefault(x=>x.Role==Role.Ilena) is not {} c)return null;
        var days=ImmutableArray.CreateBuilder<ReliefDay>(32);
        int first=At(1201),previous=-1;
        for(int minute=first;minute<=At(10101);minute+=Day)
        {
            var snapshot=Facts(c with {Minute=minute});
            var desk=snapshot.Office;
            var money=snapshot.Payments;
            int more=previous<0?0:desk.Delivered-previous;
            previous=desk.Delivered;
            bool cargo=snapshot.Market.ArrivalDay>=0 && snapshot.Market.ArrivalDay<=minute/Day;
            string status=money.Authorized==0?(desk.Verified && desk.Listed<1000?"未签准，尚未补登":"追加未签准"):
                !desk.Cleared?"会商与签发":!desk.Verified?"核对底册":desk.Listed<1000?"尚未补登":
                desk.Delivered==1000?"全部签收":desk.Transfer==0?"等候市库收款":!cargo?"等候实物入城":
                desk.Transfer-desk.Reissued<10?"等候尾款":"逐户补发";
            days.Add(new(minute,desk.Verified,desk.Listed,desk.Delivered,desk.Delivered-days.FirstOrDefault()?.Delivered??0,
                more,desk.EmergencyHomes,cargo,money.Authorized,desk.Transfer,desk.Reissued,money.Due,status));
        }
        var f=Facts(c);
        var end=days[^1];
        int waiting=1000-end.Delivered;
        var arrival=days.FirstOrDefault(d=>d.Cargo);
        string arrived=arrival==null?"未到货":$"{Date(arrival.Minute):M.d} 到货";
        string route=string.Join("    ·    ",arrived,f.Is("probe","books")?"对账":"入户",
            $"誊卷 {f.Courier.Copies} 次",c.Knows("_workers")?"用证词":"未用证词",c.Knows("_petition")?"用委托":"未用委托");
        string headline=end.Grant==0 && f.Is("response","hold")?"追加款未能签准，原册也没有补登。先回到御前处理款项，再请伊蕾娜补齐名册。":
            f.Is("response","hold")?"本年保留原册，复核后也未把人补进名册。":
            !end.Verified?"复核还没做完，发放员手里只有旧清册。":
            end.Grant==0 && f.Is("reviewSeal","return")?"重审后再次退回，本年未能签准。":
            end.Grant==0?f.Is("seal2","return")?"退回后的复议排到明年，本年没有追加款可用。":"冬赈追加没有取得签准，市库无款可发。":
            !end.Cargo?"款在市库，等到年末也没有物资入城。":
            waiting==0?$"到 {Short(days.First(d=>d.Delivered==1000).Minute)} 零时，最后一户也已签收。":
            end.Remainder<10 && end.Owed>0?$"中央尚欠 {end.Owed:#,##0.##} 洛朗。市库余款凑不出最后一户的十洛朗。":
            $"年内实际发了 {days.Count(d=>d.Today>0)} 天，最多一天 {days.Max(d=>d.Today)} 户，仍有 {waiting} 户来不及领。";
        var (role,key)=end.Grant==0?(Role.Oswin,f.Is("reviewSeal","return")?"reviewSeal":f.Is("seal2","return")?"seal2":
                f.Is("reviewVote","no")?"reviewVote":f.Is("vote2","no")?"vote2":f.Is("vote","no")?"vote":"deal"):
            f.Is("response","hold")?(Role.Ilena,"response"):
            end.Owed>0 && end.Remainder<10?(Role.Ilena,"travel"):
            arrival==null || arrival.Minute>At(1225)?(Role.Oswin,"coal"):
            f.Is("probe","books") && waiting>0?(Role.Ilena,"probe"):(Role.Ilena,"plan");
        string accounting=$"车费 {f.Payments.Fare:#,##0.##} 洛朗，追加转市库 {end.AtCity:#,##0.##}，实发 {end.Distributed:#,##0.##}，市库留款 {end.Remainder:#,##0.##} 洛朗。";
        // 封卷时实际交到人手里的数目和入卷凭据，决定元旦早晨看见谁。后来得到的材料不能倒改街景。
        string ending=end.Grant==0?(f.Is("reviewSeal","return") || f.Is("seal2","return")?"return":"none"):
            f.Is("response","hold")?"hold":
            waiting==1 && end.Owed==1 && end.Remainder==9?"coin":
            waiting>0 && (arrival==null || arrival.Minute>At(1225))?"freight":
            waiting>0?"closed":c.Knows("_workers")?"witness":c.Knows("_petition")?"envelope":
            end.Today>0?"midnight":"paid";
        var leaf=_pack.Book.StreetEndings[ending];
        leaf=leaf with{ Text=leaf.Text.Replace("{missing}",waiting.ToString()).Replace("{received}",end.Delivered.ToString()) };
        return new(_save.Id,_save.Name,_save.Origin,days.MoveToImmutable(),accounting,headline,route,role,key,ending,leaf);
    }
}
