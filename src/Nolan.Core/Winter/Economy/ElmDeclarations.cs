using System.Collections.Immutable;
using static Nolan.Core.Winter.Economy.ElmStance;
using static Nolan.Core.Winter.Economy.WinterCalibration;

namespace Nolan.Core.Winter.Economy;

public enum ElmStance { Hidden, Wait, Oppose, Conditional, Support }

/// <summary>不传时取第 27 章基准账和本案公开诉求。金额用洛朗，失工和地方提案议席均为 0 至 100 的百分数。</summary>
public sealed record ElmLocalContext(decimal? Revenue = null, decimal? Levy = null, decimal? Cash = null,
    decimal IdlePercent = 0, decimal? DirectPercent = null, decimal? WarrantPercent = null);

/// <summary>查验、议会直接取卷、交权、新君实权、追加军费。每一栏都是本城市议会的态度。</summary>
public sealed record ElmDeclaration(string Name, bool Core, bool Focus, bool Published,
    ElmStance Inspect, ElmStance Direct, ElmStance Transfer, ElmStance Authority, ElmStance Funds,
    string Text, string Source, string Reason);

public sealed record ElmDeclarationView(bool Published, string Summary, ElmDeclaration[] Cities);

/// <summary>第 45 章专题的只读试算。调用者保管已经发生的交涉、送达和期限，本表没有政治或财政写入权限。</summary>
public static partial class ElmDeclarations
{
    private enum Promise { None, Due, Offered, Honored, Broken }
    private readonly record struct Case(int Phase, bool Court, bool HandedOver, bool Public, bool Settled, Promise Elm);
    private readonly record struct Reply(ElmDeclaration Row, decimal Urgency);
    private static readonly ImmutableArray<PopulationTable> Towns = [.. Cities.Select(PopulationTable.Open)];

    public static string Label(ElmStance stance) => stance switch
    {
        Hidden => "未公开", Wait => "待议", Oppose => "反对", Conditional => "有条件", Support => "支持",
        _ => throw new ArgumentOutOfRangeException(nameof(stance))
    };

    public static ElmDeclarationView Read(int phase, bool promised = false, string cityAction = "",
        bool courtAccepted = false, bool transferred = false, bool publicFindings = false, bool settled = false,
        bool visible = true, bool cityDelivered = false, bool cityBroken = false,
        IReadOnlyDictionary<string, ElmLocalContext>? local = null)
    {
        if (phase is < 0 or > 4) throw new ArgumentOutOfRangeException(nameof(phase));
        // 未收到声明的角色不能从排序、重点标记、来源、理由或摘要反推尚未公开的条件。
        if (!visible || phase < 3)
            return new(false, "尚未收到可阅的市议会声明。",
                [.. Cities.Select(c => new ElmDeclaration(c.Name, Core(c.Name), Core(c.Name), false,
                    Hidden, Hidden, Hidden, Hidden, Hidden, "未公开", "", ""))]);

        if (local != null && local.Keys.Any(name => !Letters.ContainsKey(name)))
            throw new ArgumentException("Unknown city.", nameof(local));
        var vow = cityAction switch
        {
            "honor" when promised => Promise.Honored,
            "pledge" when !promised => Promise.Offered,
            "" or "decline" => promised ? Promise.Due : Promise.None,
            _ => throw new ArgumentException("Invalid promise history.", nameof(cityAction))
        };
        if (vow != Promise.None)
            vow = cityBroken ? Promise.Broken : cityDelivered ? Promise.Honored : vow;
        var state = new Case(phase, courtAccepted, transferred, publicFindings, settled, vow);
        var replies = Towns.Select(t => Answer(t, state, local?.GetValueOrDefault(t.District.Name))).ToArray();
        // 核心城不占两个额外交涉位置。同分时沿用第 27 章表序。
        var extra = replies.Where(r => !r.Row.Core).OrderByDescending(r => r.Urgency)
            .Take(2).Select(r => r.Row.Name).ToArray();
        return new(true, $"二十城各自具文。另访{string.Join("、", extra)}。地方声明不计入中央议席。",
            [.. replies.Select(r => r.Row with { Focus = r.Row.Core || extra.Contains(r.Row.Name) })]);
    }

    private static bool Core(string name) => name is "洛维恩" or "铎林";

    private static Reply Answer(PopulationTable town, Case state, ElmLocalContext? local)
    {
        var city = town.District;
        var letter = Letters[city.Name];
        var promise = city.Name == "白榆" ? state.Elm : Promise.None;
        var figures = local ?? new ElmLocalContext();
        var revenue = figures.Revenue ?? city.PriorRevenue;
        var due = figures.Levy ?? TaxSchedule.Old.Assess(revenue);
        var cash = figures.Cash ?? Settlement.Post(revenue * MaintenanceBuffer);
        if (revenue < 0 || due < 0 || cash < 0 || figures.IdlePercent is < 0 or > 100 ||
            figures.DirectPercent is < 0 or > 100 || figures.WarrantPercent is < 0 or > 100 ||
            (figures.DirectPercent ?? 0) + (figures.WarrantPercent ?? 0) > 100)
            throw new ArgumentOutOfRangeException(nameof(local));

        // 两个地方提案互斥，未过半则保留本城原来的主张。居民职业不折为地方议席。
        var motion = figures.DirectPercent > 50 ? Motion.Chamber
            : figures.WarrantPercent > 50 ? Motion.Warrant : letter.Motion;
        var workers = town.Livelihoods[(int)Livelihood.IndustrialWorker - 1];
        decimal share = workers * 100m / town.Employed;
        var lostPay = Settlement.Post(workers * figures.IdlePercent / 100 * 24 * DailyPay);
        // 独立压力测试：追加军费按每人四十赫勒询价。常饷与本次询价分开，既不拨款也不扣钱。
        var requested = town.Residents * .40m;
        bool tight = cash < requested + lostPay || due >= revenue;
        bool unrest = figures.IdlePercent >= 10;
        bool pressure = state.Phase == 4 && !state.Settled;
        var inspect = Inspect(letter.Request, state);
        // 续查可以得到支持，但仍须另问议会能否直接命令档案官。
        var direct = motion switch
        {
            Motion.Chamber when figures.DirectPercent > 50 || letter.Request == Request.Charter => Support,
            Motion.Chamber => Conditional, Motion.Warrant => Oppose,
            _ when letter.Request is Request.List or Request.Garrison => Oppose,
            _ => Wait
        };
        var transfer = Transfer(letter.Request, motion, promise, state, unrest);
        var authority = motion switch
        {
            Motion.Chamber => Oppose, Motion.Warrant => Support,
            _ when promise == Promise.Broken => Oppose,
            _ when promise == Promise.Honored => Support,
            _ when unrest || tight => Conditional,
            _ => pressure ? Conditional : Wait
        };
        var funds = letter.Request == Request.Trade || tight || unrest ? Oppose
            : state.Settled ? Wait
            : letter.Request == Request.Order && motion == Motion.Warrant && !pressure ? Support
            : motion == Motion.Chamber ? Oppose : Conditional;

        // 试排交涉次序。白榆有书面约定时提高回访优先级，履约只改变答复。
        var taxShare = revenue == 0 ? 100 : Math.Min(100, 100 * due / revenue);
        var dispute = motion switch { Motion.Chamber => 12, Motion.Warrant => pressure ? 24 : 10, _ => 0 };
        decimal urgency = taxShare + share / 2 + figures.IdlePercent + dispute
            + (tight ? 8 : 0) + (promise == Promise.None ? 0 : 100);
        var source = $"市议会公函 · {(local == null ? "基期" : "试算")}留款{(revenue - due) / 10000:0.##}万 · 工人{share:0.#}%";
        var reason = Explain(letter.Request, promise, state, figures, tight);
        if (taxShare >= 40 && !tight && promise == Promise.None)
            reason += $"上缴占实收{taxShare:0.#}%，须优先核账。";
        var text = figures.DirectPercent > 50 ? "市议会过半议席赞成本案由议会直接取卷，其余条件另议。"
            : figures.WarrantPercent > 50 ? "市议会过半议席要求先取得御前签令，其余条件另议。"
            : letter.Text;
        return new(new(city.Name, Core(city.Name), false, true, inspect, direct, transfer, authority, funds,
            text, source, reason), urgency);
    }

    private static ElmStance Inspect(Request request, Case state) => request switch
    {
        Request.Order => state.HandedOver ? Support : Conditional,
        Request.Witness or Request.Damages or Request.Charter or Request.Families => Conditional,
        Request.Relief => state.Public ? Support : Conditional,
        Request.Deadline => state.Settled && state.Court ? Support : Conditional,
        _ => state.Court ? Support : Conditional
    };

    private static ElmStance Transfer(Request request, Motion motion, Promise promise, Case state, bool unrest)
    {
        if (promise == Promise.Broken) return Oppose;
        if (promise == Promise.Honored) return Support;
        if (promise is Promise.Offered or Promise.Due) return Conditional;
        if (request == Request.Order) return Oppose;
        if (request is Request.Charter or Request.Witness or Request.Garrison or Request.Families) return Conditional;
        if (unrest) return Conditional;
        if (request == Request.Deadline && motion != Motion.Warrant && state.Court) return Support;
        if (state.Phase == 4 && !state.Settled && motion != Motion.Warrant) return Support;
        return state.Settled || state.HandedOver ? Conditional : Wait;
    }

    private static string Explain(Request request, Promise promise, Case state, ElmLocalContext local, bool tight)
    {
        if (promise != Promise.None)
            return promise switch
            {
                Promise.Due => "旧诺仍待兑现。市议会要求先送冬赈核对表，再谈交权。",
                Promise.Offered => "新约限七日内送冬赈核对表。签约后仍须等表送到。",
                Promise.Honored => "市议会已收到隐去姓名的冬赈核对表，转而支持交权。",
                _ => "冬赈核对表逾期未到。市议会撤回对交权的有条件支持。"
            };
        if (local.DirectPercent > 50 || local.WarrantPercent > 50) return "市议会另行表决，取卷主张依地方多数确认。";
        if (local.IdlePercent >= 10) return $"本地工人失工{local.IdlePercent:0.##}%，先保生计，反对追加军费。";
        var reason = request switch
        {
            Request.Trade => "货款须按期解付，拒绝为封存之争追加军费。",
            Request.Order when state.HandedOver => "原件已移交，查验可办。交权仍须另有生效文书。",
            Request.Order when state.Phase == 4 && !state.Settled => "现场对峙牵涉征调，须再核御前签令，军费另议。",
            Request.Order => "坚持御前签令，原有受命关系继续有效。",
            Request.Families => "法院认定和议会给家属的答复分开，仍请议会公布答复。",
            Request.Relief when !state.Public => "仍等公开认定，外地家属才能据此补证。",
            Request.Relief => "主要认定已公开，可据此补证。赔偿另议。",
            Request.Witness => "受理后仍请确认外城证词和公布期限。",
            Request.Damages => "法院受理、死因更正与赔偿落实各须另行核实。",
            Request.Charter => "认可议会取卷，交权还要看两院案是否按期送审。",
            Request.Deadline when !state.Settled => "法院受理与订明期限分开，仍须交验安排。",
            _ when state.Settled => "已谈妥交验，交权与拨款仍按各自手续办理。",
            _ when state.Phase == 4 => "现场命令尚待解决，交权条件已重新审议。",
            _ when state.Court => "法院已受理，支持查验。原件与拨款仍须分办。",
            _ => "先等法院受理，再议查验办法。"
        };
        return tight && request != Request.Trade ? reason + "市库余力不足，拒增军费。" : reason;
    }
}
