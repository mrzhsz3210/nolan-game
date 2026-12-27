using System.Collections.Immutable;

namespace Nolan.Core.Winter.Politics;

public static partial class ElmContest
{
    private const string Emperor = "Oswin", Princess = "Ilena", Neither = "Neutral", Elm = "白榆";
    private static string Other(string role) => role == Emperor ? Princess : Emperor;
    private static string NameOf(string role) => role switch
    {
        Emperor => "御前", Princess => "公主", _ => "中立"
    };

    // 地方诉求取本卷公开条件。开局的整数是合成历史底数，另叠加当地议会构成、经济和本局旧案。
    private sealed record Profile(string Name, string Interest, string Local, int Court, int Office,
        string Drift, bool Shared = false, bool Joint = false)
    {
        internal ElmPie Opening(ElmContestStart start)
        {
            if (Name == Elm)
                return new ElmPie(Court, Office, 100 - Court - Office)
                    .Move(Emperor, Neither, (1000 - start.ElmDelivered) / 100m)
                    .Move(Princess, Neither, (1000 - start.ElmDelivered) / 200m);
            var city = PoliticalAtlas.Cities.Single(c => c.Opinion.City == Name);
            decimal royal = city.Council.Shares[WinterPoliticsData.Crown] / 20m + city.Growth * 10;
            decimal office = city.Council.Shares["local"] / 20m + (city.Support - 50m) / 40m;
            return new(Court + royal, Office + office, 100 - Court - Office - royal - office);
        }
    }

    // 洛维恩、铎林同样只计一城。各地试办事项都限于本机关能够受理的部分。
    private static readonly ImmutableArray<Profile> Profiles =
    [
        new("洛维恩", "法院查验须列出文件", "列明可交验的公文", 41, 33, Emperor, true),
        new("铎林", "死因核对与遗属申诉", "安排登记更正接待", 30, 42, Princess),
        new("维廷根", "河港货款照常结算", "核对货栈结算清单", 31, 39, Princess),
        new("提登明德", "船货结款与拨款分办", "协调港务结账日程", 40, 33, Emperor),
        new(Elm, "冬季缓征与外地遗属补证", "核对冬赈窗口名册", 38, 35, Neither, true),
        new("施泰因布吕克", "查验期限须能查到", "核对车站公示安排", 37, 34, Emperor),
        new("科恩费尔德", "收粮所接收补证", "安排收粮所收件", 40, 31, Princess),
        new("魏登哈芬", "河运拨款等候明复", "汇齐河运拨款问件", 32, 40, Princess),
        new("基弗瑙", "山中证人要能寄交陈述", "公布山地来信收件处", 25, 30, Neither),
        new("希尔施富特", "渡口代收外城证词", "安排渡口收件时段", 32, 39, Princess, true),
        new("米伦施泰因", "外城证词与公布日期", "开列外城证词回执", 31, 42, Princess),
        new("施瓦茨坦", "现行命令继续有效", "校对仍有效的命令", 42, 32, Emperor),
        new("弗罗斯特托尔", "常饷从原科目支付", "分列常饷与新请款", 47, 29, Emperor, false, true),
        new("罗滕瓦尔", "家属须收到公开答复", "核对家属收件渠道", 43, 28, Emperor, false, true),
        new("艾森格拉特", "征调须有合法文书", "查核现有征调凭据", 29, 30, Neither),
        new("朗根塔尔", "饲料与常饷不受耽误", "复核饲料交付日期", 42, 30, Emperor, false, true),
        new("席尔夫布赫特", "死因更正与赔偿分办", "分列更正和赔偿请求", 32, 43, Princess),
        new("萨尔茨里特", "继位书和拨款令分列", "安排两类文书分册", 26, 31, Neither),
        new("魏桑德", "粮栈认核验后的文书", "校对粮栈交接依据", 43, 31, Emperor),
        new("叙德代希", "两院议案应依期送审", "核对送审程序", 37, 34, Princess, true)
    ];
}
