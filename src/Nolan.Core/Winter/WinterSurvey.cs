using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.WinterTime;

namespace Nolan.Core.Winter;

public sealed partial class WinterSession
{
    public StatisticsView? Statistics(int month=-1,bool original=false)
    {
        var c=Active??_save.Finished.FirstOrDefault(s=>s.Role==Role.Oswin);
        if(c is not {Role:Role.Oswin} || !Facts(c).Crown.Bank || c.DeliveredReports==0) return null;
        int last=c.Reports.Take(c.DeliveredReports).Where(r=>!r.Addendum&&!r.Annual)
            .Select(r=>Date(r.At).Month).DefaultIfEmpty().Max();
        if(last==0 || month>last || month==0 && last!=12 || month< -1)return null;
        if(month==-1)month=last==12?0:last;
        int asOf=c.Minute/Day;
        if(c.DeliveredReports<c.Reports.Length)asOf=Math.Max(0,asOf-1);
        var ledger=WinterMarket.Statistics(month,asOf,delivered:c.Knows("supplement") && !original,
            receivedDay:Days(1204));
        return ledger.Available ? ledger:null;
    }
}

internal static partial class WinterReading
{
    private static StatisticsView Production(WinterFacts f,int month,bool closing=false) =>
        WinterMarket.Statistics(month,f.Today+(closing?1:0),delivered:f.Has("supplement"),receivedDay:Days(1204));

    private static string ProductionReport(WinterFacts f,int month,bool closing=false)
    {
        var sheet=Production(f,month,closing);
        string scope=sheet.Corrected?"两城补报齐备，":sheet.Reported==18?"十八城齐报，两城迟报。":"";
        return scope+(sheet.Reported<20?"初估":"")+
            $"实际产出 {Amount(sheet.Real/10000m)} 万洛朗（1027 年价）。";
    }
    private static string RevisionNote(WinterFacts f)
    {
        var sheet=Production(f,11);
        return $"两城补报齐备。十一月同口径实际产出由初估 {Amount((sheet.Real-sheet.Correction)/10000m)} 万更正为 {Amount(sheet.Real/10000m)} 万洛朗。"+
            $"增加的 {Amount(sheet.Correction/10000m)} 万计入十一月，原报留存。";
    }
}
