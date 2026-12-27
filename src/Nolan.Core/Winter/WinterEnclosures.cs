using static Nolan.Core.Winter.WinterTime;

namespace Nolan.Core.Winter;

internal static partial class WinterReading
{
    // 撰写时封存。只以结账时看到的资料写入，不在查阅时根据后来的令状反推。
    private static IEnumerable<ReportSection> Attachments(WinterFacts f,int month,bool annual)
    {
        string scope=annual?"本年累计":"截至本月";
        var pay=f.Payments;
        if(f.Part.Role==Role.Oswin)
        {
            yield return new("财政部","地方上缴与专项支出",
                $"{scope}中央实收地方上缴 {Unit(f.Market.PaidTax)}。白榆仓场中央已支 {Unit(pay.CentralWorks)}，市库另出 {Unit(pay.LocalWorks)}。"+
                (month<11?"未列冬赈追加款。":Approval(f)));
            yield return new("中央政务会议","办理与交接",
                (f.Crown.Authorized?"敕令已经送达，由伊蕾娜主持。":"尚待御前授权。")+
                (month<9?"本年仓场方案仍待议。":f.Working?
                    (f.Is("yard","deputy")?"仓场交由伊蕾娜督办。":"本案留在御前。")+
                    (f.Yard.Complete?"工程已经验收。":"施工未完。"):"白榆仍用旧货站。"));
            if(f.Crown.Academy)yield return new("帝国研究院","课题与实支",
                !f.Has("study")?"三份提案已经收齐，待御前择定。":
                (f.Is("study","audit")?"交叉核册法":f.Is("study","tools")?"木作夹具":"炉膛余热")+
                $"，{scope}实际支出 {Unit(f.Market.ResearchCost)}。"+(f.AtLeast(801)?"已结题。":"预计八月一日结题。"));
            if(month>=10)yield return new("议会秘书处","立法与本冬追加",
                f.Crown.TaxStage+(month>=11?Ballot(f):"追加案尚未排入常会。"));
            yield break;
        }
        if(month==12 && Received(f) is {} side)
            yield return new(side.Author,side.Headline,side.Account);
        if(f.Part.Role!=Role.Ilena)yield break;
        yield return new("内务部","承办公务",
            (f.Office.Chair?"本月按敕令办理。":"待授权。")+
            (month>=11?DispatchRecord(f):"例行公务由承办部门登记。白榆冬赈尚未调卷。"));
        if(month<11)yield break;
        yield return new("财政部","白榆收支回单",Approval(f)+$"调卷车费已支 {Unit(pay.Fare)}。"+
            (month<12?"尚未收到追加款。":
                $"市库实收 {Unit(pay.Transfer)}，中央尚欠 {Unit(pay.Due)}。已补发 {Unit(f.Office.Reissued)}，市库留款 {Unit(pay.Transfer-f.Office.Reissued)}。"));
        yield return new("社会事务部","名册与救济",
            month==11?"两年前后对读。上期 950 户登记，900 户签收。本期 800 户登记，800 户签收。尚未核对应领范围。":
            "上报原册 800 户全部签收。"+Relief(f)+$"临时食宿 {f.Office.EmergencyHomes} 户另列。");
        if(month==12)yield return new(f.Crown.Inspector && f.Is("response","refer")?"监察机关":"复核组",
            "证据与后续",Field("finding",f));
    }
}
