using System.Collections.Immutable;

namespace Nolan.Core.Winter.Economy;

public static partial class ElmDeclarations
{
    private enum Motion { Court, Chamber, Warrant }
    private enum Request { List, Trade, Relief, Deadline, Freight, Witness, Order, Garrison, Families, Damages, Charter }
    private sealed record Letter(Motion Motion, Request Request, string Text);

    // 各城在本次试演提出的公开要求。这里只存条件，是否满足要读当时的交涉和法律进度。
    private static readonly ImmutableDictionary<string, Letter> Letters =
        new Dictionary<string, Letter>(StringComparer.Ordinal)
        {
            ["洛维恩"] = new(Motion.Court, Request.List, "法院的门照开。请把交验的每份文件列明，赔偿款另案议决。"),
            ["铎林"] = new(Motion.Court, Request.List, "本市为核对死因登记申请查验。请把原件交原合议庭，赔偿拨款另案提请。"),
            ["维廷根"] = new(Motion.Court, Request.Trade, "请法官核对原件。港货照常结算，本市不为封存之争加开军费。"),
            ["提登明德"] = new(Motion.Court, Request.Trade, "船货到了就得结款。继承文书核实后照常解款，封存之争不加军费。"),
            ["白榆"] = new(Motion.Court, Request.Relief, "请公布主要认定，准外地遗属补证。缓征照原裁定，冬赈窗口照开。"),
            ["施泰因布吕克"] = new(Motion.Court, Request.Deadline, "请把查验期限张贴出来。交接文书齐备，本市愿当日接奉。"),
            ["科恩费尔德"] = new(Motion.Court, Request.Relief, "请把认定送到收粮所，方便外地遗属添证。已经准许的缓征仍须保留。"),
            ["魏登哈芬"] = new(Motion.Court, Request.Freight, "河运拨款请御前明复。核验书送到港口，再改收款抬头。"),
            ["基弗瑙"] = new(Motion.Chamber, Request.Witness, "请议会续查。法院如另订公布日期，也请准许山里的证人寄送书面陈述。"),
            ["希尔施富特"] = new(Motion.Chamber, Request.Witness, "渡口可收外城证人的书面陈述。请把交卷和回避的保证附在交接书后。"),
            ["米伦施泰因"] = new(Motion.Chamber, Request.Witness, "本市主张议会续查。改由法官查验，须收外城证词，列明公布日期。"),
            ["施瓦茨坦"] = new(Motion.Warrant, Request.Order, "调卷请先取御前签令。退位生效以前，本市仍按原有命令办事。"),
            ["弗罗斯特托尔"] = new(Motion.Court, Request.Garrison, "北境常饷请照原预算支给。旧案另卷查验，继位后也请确认常饷。"),
            ["罗滕瓦尔"] = new(Motion.Court, Request.Families, "请议会公开给家属的答复。驻军常饷仍从原科目支给。"),
            ["艾森格拉特"] = new(Motion.Warrant, Request.Order, "请御前签令交卷。若强行阻拦法院查验，本市撤回对征调的支持。"),
            ["朗根塔尔"] = new(Motion.Court, Request.Garrison, "请法官公布主要认定。北境饲料和常饷照原预算支给，交接时另行确认。"),
            ["席尔夫布赫特"] = new(Motion.Chamber, Request.Damages, "本市愿议会续查。若走法院，请把死因更正和具名赔偿分别办妥。"),
            ["萨尔茨里特"] = new(Motion.Chamber, Request.Damages, "请分开登记继位书和拨款令。具名赔偿与死因更正各须有答复。"),
            ["魏桑德"] = new(Motion.Warrant, Request.Deadline, "请御前交卷，法院明定查验期限。核验书一到，粮栈再改受命人。"),
            ["叙德代希"] = new(Motion.Chamber, Request.Charter, "议会可直接取卷。若改送法院，须订期限。两院案依期送审才支持交接。")
        }.ToImmutableDictionary(StringComparer.Ordinal);
}
