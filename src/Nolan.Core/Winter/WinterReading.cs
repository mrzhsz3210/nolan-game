using System.Text.RegularExpressions;
using static Nolan.Core.Winter.WinterTime;

namespace Nolan.Core.Winter;

internal static partial class WinterReading
{
    private static string Amount(decimal x) => x.ToString("#,##0.##", System.Globalization.CultureInfo.InvariantCulture);
    private static string Unit(decimal x) => Amount(x) + " 洛朗";
    private static string Managed(WinterFacts f) => f.Mode switch
    {
        "auto" => "完全托管", "assisted" => "宏观调控", "full" => "全面管理", _ => "旧结算机构"
    };
    private static string Location(string id) => id switch
    {
        "shift" or "credit" => "工场现场", "print" => "排字房", "proof" => "厂舍门前", "ask" => "市府",
        _ => "白榆"
    };
    private static string Ballot(WinterFacts f)
    {
        var c = f.Crown;
        if(c.Vote == "pending")
            return f.Has("agenda") ? $"追加案定于{(f.Is("agenda","budget") ? "十二" : "十一")}月十日表决。" : "本月尚未排定追加案。";
        string note = c.Vote switch
        {
            "tie" => "请投决胜票。", "passed" => (c.Yes == c.No ? "决胜通过" : "表决通过") + "，尚未签署。", "returned" => f.Seal=="return" && !f.Has("reviewSeal") && !f.Is("agenda","budget") ?
                "已退回，定于十二月五日重审。" : "已退回，排入来年首次常会。",
            "signed" => (c.Yes == c.No ? "决胜通过" : "表决通过") + "，已签署。", _ => "议会否决，三个月内不得重提同案。"
        };
        return $"赞成 {c.Yes}    反对 {c.No}    弃权 {c.Abstain}。{note}";
    }
    private static string Approval(WinterFacts f) => f.Signed ?
        $"{Short(f.FundDay * Day)}，御前签准增拨 2,000 洛朗。这是支出上限。" :
        f.Crown.Vote switch
        {
            "rejected" => "追加案已遭否决，本冬没有这项追加额度。",
            "returned" => "御前将追加案退回，重审前不能动用这笔钱。",
            _ => "追加案仍在议程中，暂不能作拨款依据。"
        };

    private static string Relief(WinterFacts f)
    {
        var o = f.Office;
        return !o.Verified ? "应领范围尚未独立核实。" :
            $"应领 {Amount(o.Eligible)} 户，已领 {Amount(o.Delivered)} 户，仍缺 {o.Missing} 户。覆盖 {100m*o.Delivered/o.Eligible:0.#}%。";
    }

    private static string Receipts(WinterFacts f) => f.Client ?
        "申请人已有编号回执。回执证明收件，不证明已经领到冬赈。" :
        f.Is("retainer","oral") ? "本次只提供咨询。材料由本人保管。" :
        f.Is("consent","withdraw") ? "申请人收回了补证，委托止于咨询，未代交。" :
        f.Is("file","self") ? "申请人决定亲自递交，事务所没有代收凭据。" :
        f.Is("consent","private") ? "已核定补证用途，尚未交件。" :
        f.Has("retainer") ? "取得住址补登委托，交件前还须本人确认。" : "尚未见到来访人。";

    private static string Art(WinterFacts f) => f.Is("records","needle") ? "换上新针，留声匣里那阵细细的沙声没了。" :
        f.Is("shop","skirt") ? "新裙摆在镜子前打开，转了两圈，刚好没碰到椅背。" :
        f.Is("errand","mend") ? "手套补好以后，线脚藏进了掌心。" : "灯芯挑短了，省下的钱还在那个熟悉的纸袋里。";
    private static string Afternoons(WinterFacts f) => f.Tea ? "路易泽已经在邮局门口等她。抱着盒子不方便开门，这件事倒是真的。" :
        f.Is("return","door") ? "塞莉斯汀今天约了回访。她可以去街口接他，或者把那支舞练完。" :
        "车夫替妹妹去取包裹了。晚饭还早，商铺的灯一盏接一盏地亮起来。";
    private static string Risk(WinterFacts f) => f.Exposure >= 4 ? "偏高" : f.Exposure >= 2 ? "渐受注意" : "平静";
    private static string Docket(WinterFacts f) => f.Copies == 320 ? "报馆印行" : f.Copies == 60 ? "工友传阅" : "尚未付印";
    private static string Estimate(WinterFacts f)
    {
        // 一个车日的煤耗作为调查前的上下浮动，区间不跨过「缺口为零」和「全额受阻」。
        var spec=Economy.WinterCalibration.WinterFreight;
        var m=f.Market;
        decimal day=(decimal)spec.DailyEquivalent/spec.FuelNeed;
        string Span(decimal value,decimal scale)
        {
            if(value==0)return "大致持平";
            decimal delta=scale*day;
            decimal low=Math.Max(0,Math.Abs(value)-delta);
            decimal high=Math.Abs(value)+(f.Crisis?0:delta);
            return $"{(value>0?"上升":"下降")}约 {low:0.##}% 至 {high:0.##}%";
        }
        if(m.OutputChange==0 && m.PriceChange==0)return "按本批订单已落实的供煤量，预计冬运对产出和物价影响很小。";
        return $"按现有煤运缺口和一日运力估计，产出{Span(m.OutputChange,spec.OutputAtRisk)}，物价{Span(m.PriceChange,spec.PriceAtRisk)}。";
    }
    private static string Arrival(WinterFacts f)
    {
        int when=f.Market.ArrivalDay;
        if(f.Today>=when)return $"冬货已于{Short(when*Day)}入城。";
        int first=Math.Max(Math.Max(f.Today,Days(1218)),when-1);
        return $"据车次和卸货能力，冬货预计{Short(first*Day)}至{Short((when+1)*Day)}入城。";
    }
    private static string Work(WinterFacts f)
    {
        var m = f.Market;
        if (!f.Working) return "木作订单没有开出。没有人从这笔工程多领一天工钱。";
        if (!f.Checked) return "磨坊的工友能讲各自做了几天。没有班簿，不能把几封信当成整座仓场。";
        return $"百人合计 {Amount(m.Workdays)} 工日，结薪 {Unit(m.Wages)}。按赊购前的工钱估算，{m.ShortHomes} 户合计短 {Unit(m.Deficit)}，商铺实收另查。";
    }
    internal static string Text(string value, WinterFacts f) =>
        !value.Contains('{') ? value : Regex.Replace(value, @"\{(\w+)\}", match => Field(match.Groups[1].Value, f));

    private static string Field(string key, WinterFacts f)
    {
        var (m, o) = (f.Market,f.Office);
        return key switch
        {
            "sideLetter" => Received(f)?.Line??"",
            "freight" => Amount(f.Yard.Freight), "mode" => Managed(f),
            "impact" => Estimate(f),
            "extraDays" => f.Is("study","tools") ? "320" : "400",
            "ballot" => Ballot(f), "approval" => Approval(f),
            "sealNote" => f.Is("deal","open") ? "签署时须一并提交名册复核令。这是您给那位议员的承诺。" :
                f.Is("deal","favor") ? "承运便利的允诺留在私下。议案上只有金额。" : "这份授权只准用于本冬补登。",
            "talk" => (f.Part.Orders.FirstOrDefault(x => x.Scene == "deal")?.Won == true ?
                "他把帽子摘了下来，亲口答应投赞成票。" : "他戴好帽子出门了。没有得到保证。")+$" 已用 {Amount(f.Crown.SpentOnTalk)} 点。",
            "taxDraft" => f.Tax == null ? "" : $"{f.Tax.Terms}\n拟上缴 {Amount(f.Tax.October.Proposed/10000)} 万，民生另缺 {Amount(f.Tax.October.Gap/10000)} 万洛朗。",
            "taxStage" => f.Crown.TaxStage,
            "balanceRisk" => f.Tax is {October.Gap:>0} draft ?
                $"本稿仍有 {Amount(draft.October.Gap/10000m)} 万洛朗民生支出未落实来源。通过后仍须筹款。" :
                "本稿按试算足以保住民生专账。正式收支仍须核定。",
            "talkPrice" => Amount(f.Crown.TalkPrice),
            "transferShort"=>f.Payments.Due>0?$"中央尚欠 {Unit(f.Payments.Due)}。不足一份的尾款暂留市库。":"",
            "taxClose" => $"白榆上年实收 100 万，1029 年二月拟核 {Unit(m.Cities[4].Settled)}。二十城合计 {Amount(m.NewTax/10000)} 万洛朗。",
            "yardOffice" => !f.Working ? "仓场按旧规模办运。" :
                $"仓场已竣工，{(f.Is("yard","deputy") ? "留有御前交办的便笺" : "由御前亲督")}。验收记录仅及工程。",
            "research" => m.AuditBoost ? "交叉核册法已经结题，核查速度提高 20%。" : "核查组沿用旧法。",
            "voucher"=>o.Transfer>0?"「这两叠都写着『收讫』。这张是谁收的？」\n「白榆市库。」":
                "「这一份上，『收讫』底下怎么是空的？」\n「市库还没见到钱，殿下。」",
            "orderDone" => $"安置指令已办结，临时食宿惠及 {o.EmergencyHomes} 户。" +
                (o.Transfer > 0 ? $"市库已收 {Unit(o.Transfer)} 追加款。" : "市库尚未收到追加款。"),
            "survey" => o.Verified ? $"原册内发放率 100%。独立复核应领 {Amount(o.Eligible)} 户，原册漏列 {o.Eligible-800} 户。" : "独立复核仍在进行。",
            "proof" => o.Finding + "。", "finding" => o.Finding + "。" + o.Evidence + "。",
            "arrival" => Arrival(f),
            "aidFunds" => Field("arrival",f),
            "delivered" => Relief(f) + $"临时食宿 {o.EmergencyHomes} 户另列。",
            "warrant" => Warrant(f),
            "liquidity"=> f.Mode=="auto" ? "此项机动款 2,239 洛朗。帝国银行可自动补借。" :
                "机动款 2,239 洛朗。若需拨足两千，急递后尚差一洛朗。"+(f.Mode=="full"?$"新贷年率 {f.Payments.Rate:0.##}%。":""),
            "atStation"=> f.Courier.Delivered.HasValue?"急递已到。新旧两叠纸，都用同样的线捆着。":"车已开出，明早才能接件。先排好誊写的人。",
            "envelope"=> f.Payments.Transfer>0?TransferRecord(f):"市库须另凭政务指令领款，签批不能作实付凭据。",
            "transfer"=> TransferRecord(f),
            "courierDone"=> DispatchRecord(f),
            "column" => f["argument"] switch
            {
                "time" => "稿样最上面印着《等活的日子》。那七个格子刚好排满一行。",
                "wage" => "工钱旁边印着一小行字。‘照您自家买的分量，今天还剩多少？’",
                _ => "卡拉给两栏各添了一行小字。左边问‘今天做了多久’，右边问‘领的钱够过几天’。"
            },
            "clerk" => f.Is("secondDesk","quote") ? "今晨重抄的那句话，如今能说清是谁讲的了。" :
                f.Client ? "回执只准交到本人手里。收件簿上的号码可以和存根对读。" : "没有受托的事，他没有在那一栏签字。",
            "afterVisit" => (f.Is("return","door") ? "街口的灯刚亮就见到了人。" : "回信已经在邮袋里。") +
                (f.Is("lunch","snack") ? "那只小圆面包还在他的大衣口袋里。" : "书页上的铅笔点蹭在了他的大拇指上。"),
            "career" => (f.Is("aftercare","office") ? "来年再到书记员那里学核验收件簿。" : "年后再跟着送件，走过这条路就不容易指错门。") +
                (f.Is("homecoming","study") ? "办案笔记已经换了新的一页。" : "这件小事他在饭桌上讲过一遍。"),
            "morn" => f.Is("knock","tea") ? "这回，早茶已经有人替她端来了。轻轻两下敲门声，一听就知道是谁。" :
                "今天他也早早地坐在饭桌旁，指了指她的位置。上回拉开窗帘的法子倒真管用。",
            "parcel" => (f.Tea ? "上个星期陪妹妹抱回来的包裹，今早才拆开。" : "车夫上次送到家的那只包裹，今早才拆开。")+
                (f.Is("keys","first") ? "她进饭厅时，汤已经盛在碗里了。" : "她赶在开饭以前，跟早班的人一一打过招呼。"),
            "keepsake" => Art(f)+"\n"+Field("purse",f),
            "lastStep" => (f.Is("freeHour","lesson") ? "老师新教的那个转身，玛蒂尔德在回家路上又想了两遍。" : "妹妹学得比她想象中快。已经不用看她的鞋尖了。")+
                (f.Is("weekbook","letter") ? "茶杯下面的纸条翻了面，多了个大大的‘好’字。" : "小本子好好地合在桌角。"),
            "yearEnd" => f.Is("newYear","hand") ? "她把他的手带高了一点。他没再踩到她。两个人绕过那把椅子，刚好一整圈。" :
                "听他读书，读到自己也记住了那一行。她没提醒他，他已经读过一遍了。",
            "wages" => $"工场公示每人平均 {Unit(m.Wages/100)}。", "roll" => Work(f),
            "saw" => f.World.Origin==2 ? "“我亲眼见他指着厂舍那几页说‘从册上划掉’。边上那人就照着划了。”他把两个人各站在哪儿也画给她看。" :
                "“我看见有人搬来一摞簿子。后来怎样，我已经出去了。”她只记下这两句。",
            "witness" => f.Is("testimony","ask") ? Field("saw",f) : f.Checked ? "班簿已经核过。工人用手指按着自己的名字，请她再读一遍转交的用途。" :
                "手里只有匿名笔记。愿意讲给她听的那些人，没说可以把名字交出去。",
            "organise" => $"{Docket(f)} {f.Copies} 份，联系 {f.Contacts} 人。活动处境{Risk(f)}，结余 {Unit(f.PressFund)}。",
            "walked" => f.Is("diary","door") ? "清晨走过这条路，临街的门就是信封上那扇。" : "告示上写得清楚，厂舍住户可由邻里或工会补证。",
            "replyLetter" => f.Roll == "focus" || !f.Working ? "那天，没上成班的还有我。" : "大家的名字都写上了。劳烦下回把日子也印上。",
            "receipt" => Receipts(f), "companion" => f.Is("afternoon","walk") ? "家里有人说会在街口等他。" : "出门前还要给家里捎个口信。",
            "price" => $"市集的食品比价单上，一份冬月食品折 {Unit(m.Food)}。",
            "afternoon" => Afternoons(f), "practice" => f.Tea ? "先陪妹妹取件，再练一小段" : "回家练舞",
            "practiceNote" => f.Tea ? "按约赴邮局，傍晚再回家" : "把这一段午后全留给自己",
            "pastry" => $"今天一份要 {Unit(Math.Round(m.Food/3,2))}，纸封里还剩 {Unit(f.Personal)}。",
            "music" => Art(f), "purse" => $"留给自己的 18 洛朗，花掉 {Amount(18-f.Personal)}，还剩 {Unit(f.Personal)}。",
            "personalEnd" => f.Is("dance","stay") ? "他读到睡着，书扣在胸口。她把灯吹灭，没叫醒他。" : "整支舞终于没在第三小节停下来。明天还要再跳一遍。",
            _ => throw new InvalidDataException($"未定义的试演文字 {key}。")
        };
    }

    internal static Ending End(WinterFacts f) => f.Part.Role switch
    {
        Role.Oswin => new(f.Signed ? "签过字的冬天" : "空着的拨款栏", Text("{approval}\n{taxClose}", f)),
        Role.Ilena => new(f.Office.Missing == 0 ? "装订线刚好够长" : "还在等的人", Text("{delivered}\n{finding}",f)),
        Role.Karla => new(f.Workers ? "允许转交的那句话" : "留在工友之间", Text("{organise}",f)),
        Role.Celestin => new(f.Client ? "有号码的回执" : "由他自己决定", Text("{receipt}\n{career}",f)),
        _ => new(f.Is("newYear","listen") ? "又读了一遍" : "完整的一支舞", Text("{purse}\n{yearEnd}",f))
    };

    internal static Ending Chorus(WinterFacts f)
    {
        var m = f.Market;
        var line = f.Office.Missing == 0 ? "门开了" : "还有人等着敲门";
        return new(line, $"市府当初写下的“全数发清”，说的是清册上的 800 户。{Relief(f)}\n\n" +
            $"另看木作工场的百户样本，合计工钱 {Unit(m.Wages)}，{m.ShortHomes} 户在赊购前仍有缺口。" +
            $"商铺实收 {Unit(m.Receipts)}，" +
            (m.OnCredit > 0 ? $"已赊 {Unit(m.OnCredit)}。" : "没有新记赊欠。") +
            $"此后仍缺 {Unit(Math.Max(0,m.Deficit-m.OnCredit))}。" +
            "\n\n" + (f.Part.Knows("_workers") ? "核查组收到了卡拉转交的证词。" : f.Workers ? "卡拉篇补交了证词。公主原卷尚未采用。" : "证词没有离开工会。") +
            (f.Part.Knows("_petition") ? "补登委托入了案，收件凭据交回本人。" : f.Client ? "事务所后来补交了材料，原卷未用这份委托。" : "申请人手里留着自己的材料。") +
            (f.Together ? "回访的路上，两人在街口碰了面。" : Field("personalEnd",f)));
    }
}
