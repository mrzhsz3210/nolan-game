using Nolan.Core.Winter.Economy;

namespace Nolan.Core.Winter;

public sealed record SuccessorRecord(PlanBoard Earlier, PanelLine[] Directions, string[] Trust);

public sealed partial class WinterSession
{
    public SuccessorRecord? NewReign(TransferView transfer)
    {
        if (!transfer.HandedOver || Active!=null || !IsDone(Role.Ilena))return null;
        var chapter=_save.Finished.Single(t=>t.Role==Role.Ilena);
        var before=WinterReading.Plan(Facts(chapter));
        var old=before with{Tiles=before.Tiles.Select(t=>t with {Current=false,Paper=null}).ToArray(),
            Slots=["中央政务会议","旧卷","部门来报","封存"],Caption="只读回看这个冬天主持的政务。继位后不从旧节点恢复施政。"};
        var facts=Facts(chapter);
        var o=facts.Office;
        string town=o.Missing<0?"市府称名册内已经发清。旧卷没有独立复核的定数，名册外的来信还须一件件查。":
            o.Missing==0?"那年年末，独立核过的住户全部签了名。下一次，市府得把名册外来的信也编上号。":
            $"白榆旧卷留下 {o.Missing} 户未领记录。簿首的红印没有错，簿子装订以前，先查有没有人遗漏。";
        string delivery=facts.Working?"旧仓已经扩建。守夜人说，换了屋顶之后，再也不必在雨天轮班守着面粉。":
            "当年的旧仓没有扩建。白榆人对着一张图纸量来量去，想给货车多留一条进出的路。";
        return new(old,[
            new("国玺移交","议会登记簿和法院的核验书各存一份。"+transfer.Ruling+transfer.Consequence,"交接"),
            new("旧簿的末页",town,"白榆"),
            new("车站和仓房",delivery,"冬运"),
            new("一纸旧约","承建人来问还要不要换合同。新君名号已经登在公报上，工地上管用的仍是签约那天的墨迹。","路网"),
            new("给下一年的一封信","「下一回寄到家里的那一份，别光写着『发清』。请告诉我，门敲过几遍，是谁开的。」","新年")],
            [..transfer.TrustCaptions]);
    }
}
