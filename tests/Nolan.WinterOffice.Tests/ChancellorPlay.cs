using Nolan.Core.Winter.Office;

internal static partial class Program
{
    private static ChancellorView Page(string path)
    {
        var commands = path.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var page = WinterOffice.Chancellor(commands);
        Check(page.History.Length == commands.Length && page.Title.Length is > 0 and <= 20);
        Check(page.Detail.Length is > 0 and <= 160 && page.Choices.Length <= 4);
        Check(page.Closed == (page.Choices.Length == 0));
        Check(page.Choices.Select(x => x.Id).Distinct().Count() == page.Choices.Length);
        return page;
    }

    private static void Reaches(string path, string expected)
    {
        var page = Page(path);
        Check(page.Closed && page.Detail.Contains(expected), path + " → " + page.Detail);
    }

    private static void Invalid(string path) => Throws<ArgumentException>(() => Page(path));

    private static void DraftPlay()
    {
        Check(Page("").Choices.Select(c => c.Id).SequenceEqual(["draft","votes","document","power"]));
        const string full = "draft start nominate advance executive advance confirm advance leave finish";
        const string centre = full + " propose";
        const string through = " normal withdraw promise vote open sign seal publish effective";
        Reaches(full + " missing", "书面许可");
        Reaches(centre + " invalid short", "未能开议");
        Reaches(centre + " invalid blank", "没有决胜票");
        Reaches(centre + " reject old keep", "继续主持");
        Reaches(centre + " tie no retry" + through + " file auto all execute close", "违背");
        Reaches(full + " permit pass" + through + " throne govern", "同日卸任");
        Reaches(centre + " tie yes former two reload reload expire inherit", "永久关闭");
        Reaches("draft start appoint advance responsible advance report advance interim finish propose pass" + through +
            " throne govern", "暂时兼任");
        Reaches("draft start appoint advance executive advance direct advance both finish propose pass" + through +
            " throne govern", "继续兼任");
        Reaches("draft start elect advance limited advance report advance leave finish propose pass" + through +
            " file ordinary all execute close", "免副署");
        Reaches("draft old limit", "部分限权");
        Invalid("draft start elect advance responsible advance direct");
        Invalid(centre + " pass normal withdraw promise vote sign");
        Invalid(centre + " reject propose");
        Invalid(centre + " pass former chair");
        Invalid("draft old keep keep");
    }

    private static void CitiesPlay()
    {
        const string half = "votes normal chair two";
        Check(Page(half).Detail.Contains("50%") && Page(half + " vote open").Detail.Contains("未超过"));
        Reaches(half + " vote open expire inherit", "永久关闭");
        Reaches("votes normal withdraw abstain open expire inherit", "13 城");
        Reaches("votes suspended speak expire inherit", "13 城");
        Reaches("votes suspended speak resume lobby b vote reload expire inherit", "永久关闭");
        Reaches("votes suspended withdraw resume lobby a reload reload sign seal publish effective file auto all execute close", "没有终审权承诺");
        Check(Page("votes normal speak lobby a").Detail.Contains("52%"));
        Check(Page("votes normal speak lobby b").Detail.Contains("48%"));
        Check(Page("votes normal withdraw promise vote").Detail.Contains("13 份"));
        Check(Page("votes normal withdraw promise vote open").Detail.Contains("52%"));
        Invalid(half + " vote vote");
        Invalid(half + " vote open sign");
        Invalid("votes suspended speak promise");
        Invalid("votes normal withdraw promise vote open sign effective");
        Invalid("votes normal withdraw promise vote open sign seal publish file");
    }

    private static void OrderPlay()
    {
        Reaches("document auto all execute close", "违背");
        Reaches("document auto law stop", "未施行");
        Reaches("document auto budget complete execute close", "已转 2000");
        Reaches("document auto short execute due", "应付 1");
        Reaches("document risk ordinary a all execute close", "已副署");
        Reaches("document risk ordinary b force law complete execute close", "强行颁行");
        Reaches("document risk ordinary b revise accept all execute close", "只施行改案");
        Reaches("document risk low b talk all execute close", "余 39");
        Reaches("document risk low b hold", "40／40");
        Reaches("document risk joint b force retain all execute close", "余 35");
        Reaches("document risk joint b force replace short execute topup close", "应付 0");
        Reaches("document personal inquire meet inquire explain inquire papers receive revise accept sign all execute close", "保住");
        Reaches("document personal refuse return", "不能代奥斯温");
        Reaches("document personal refuse forward force all execute close", "强行颁行");
        Reaches("document personal refuse forward talk agree all execute close", "已副署");
        Reaches("document personal refuse forward talk decline", "保留拒签");
        Reaches("document personal revise accept refuse forward hold", "未开启");
        Invalid("document personal refuse force");
        Invalid("document personal refuse forward talk all");
        Reaches("document history signed city later", "原签字");
        Reaches("document history effect balance later", "未补造");
        Reaches("document history forced reason later", "支出 40");
        Reaches("document history forced evidence later", "同时保留");
        Invalid("document auto force");
        Invalid("document risk low b force");
        Invalid("document history signed sign");
        Invalid("document history effect reason");
        Invalid("document history forced city");
        Invalid("document personal inquire papers refuse");
    }

    private static void PowerPlay()
    {
        Reaches("power decree keep", "旧制");
        Reaches("power decree withdraw handover contact remember send close", "主持敕令已撤回");
        Reaches("power dismiss direct propose direct order handover council statement contact remember send close", "帝国仍设宰相");
        Reaches("power dismiss report propose omit", "不生效");
        Reaches("power dismiss report propose report order handover close", "正式罢免");
        Reaches("power dismiss confirm propose reject", "保留");
        Reaches("power dismiss former propose accept order handover close", "锁定");
        Reaches("power dismiss direct cancel", "继续行使");
        Invalid("power succeed interim ceremony");
        Invalid("power succeed both ceremony");
        Reaches("power succeed leave govern", "实际执政权");
        Reaches("power judge office", "回避");
        Reaches("power judge skip", "缺少独立");
        Invalid("power dismiss former propose accept order handover council");
        Invalid("power dismiss confirm propose order");
        Invalid("power dismiss report propose direct");
        Invalid("power succeed interim govern close");
        Invalid("power succeed interim govern transfer");
        Reaches("power succeed interim govern", "实际执政权");
        Invalid("power succeed leave ceremony");
        Reaches("power succeed both govern", "继续兼任");
    }
}
