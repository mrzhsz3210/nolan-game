namespace Nolan.Core.Winter;

/// <summary>末期各项依据独立输入。各城只形成一项参考，压力影响个人状态，不用来计算政治胜负。</summary>
public sealed record FinalBalance(int CrownCities, int PrincessCities, int Prestige, int Chamber, int Administration,
    int Institutions, int Events, int Next, CrownDuties Duties, string Terms, bool Shared = false, int Blows = 0)
{
    public int Score
    {
        get
        {
            if (CrownCities is <0 or >20 || PrincessCities is <0 or >20 || CrownCities + PrincessCities > 20 ||
                Prestige is <0 or >100 || Blows is <0 or >5 || string.IsNullOrWhiteSpace(Terms))
                throw new ArgumentOutOfRangeException(nameof(CrownCities));
            static int Weight(int value) => Math.Clamp(value, -2, 2);
            return Weight((CrownCities-PrincessCities)/2) + Weight((Prestige-50)/10)
                + Weight(Chamber) + Weight(Administration) + Weight(Institutions) + Weight(Events);
        }
    }
    public bool Close => Math.Abs(Score) < 4;
    public bool Absolute => Score >= 8;
    public bool Voluntary(bool? offered) => Close ? offered == true || Score + Math.Clamp(Next, -4, 4) > 0 : Score > 0;
    public string Reasons => (CrownCities+PrincessCities==0?"此案不据城市领先作判断。":$"御前 {CrownCities} 城，公主 {PrincessCities} 城。")+
        $"威望 {Prestige}。" +
        "议会" + Side(Chamber) + "，行政" + Side(Administration) + "，制度" + Side(Institutions) + "，近事" + Side(Events) + "。";
    private static string Side(int sign) => sign switch { >0 => "有利", <0 => "不利", _ => "相持" };
}

public static partial class WinterPressure
{
    // 这些是不同情况下的可重演来件，不代表正篇政治门槛。
    public static FinalBalance Example(int index)
    {
        var duties = new CrownDuties(8, 60, 0, 20, false, true, false);
        const string terms = "已经谈妥保留邮运核账制度，交接后仍依原文办理。";
        var opening = new FinalBalance(11, 6, 78, 2, 1, 1, 1, 2, duties, terms);
        return index switch
        {
            0 => opening with { Duties = duties with { Reform = 8, Efficiency = 95 } },
            1 => opening with { CrownCities = 6, PrincessCities = 11, Prestige = 31, Chamber = -1,
                Institutions = -1, Administration = -2, Events = -1, Blows = 2 },
            2 or 3 => opening with { Prestige = 50, Chamber = -1, Administration = 0, Institutions = -1,
                Events = 0, Next = index == 2 ? 2 : -2 },
            4 => opening with { Administration = 2, Duties = duties with { Cases = 14, Efficiency = 42, InCrisis = true } },
            5 => opening with { Prestige = 62, Chamber = 1, Administration = 0, Institutions = 0,
                Events = 0, Terms = "法院已收案卷，采用既有授权和依法签过的合同。" },
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };
    }

    public static Transition FinalCourse(HearingPath path, Transition original)
    {
        var x = path.Cabinet();
        if (!x.Closed || path.ReplayingCities) throw new InvalidOperationException("交接前尚有必须亲答的公文。");
        var agreement = x.Frozen ? path.CityTable() : null;
        bool removed = path.Decisions.Contains("stand") && path.Decisions.Contains("remove");
        string prior = original.Prior switch
        {
            PreviousPower.Withdrawn => "此前主持权已经撤回。继位不撤销原记录。",
            PreviousPower.Leave => "继位依宪制卸任相职，交出相印。",
            PreviousPower.Limited => "主持权限依有效的限制办理至继位。",
            _ => "主持敕令一直有效到继位。"
        };
        string terms = agreement?.Agreement switch
        {
            "counter" => "按双方原约保留邮运核账，白榆派员共同复核。",
            "terms" => "按双方原约保留邮运核账，依约派员复核。",
            _ => "未签署邮运核账协议，不另加派员义务。"
        };
        // 没有发生两令争夺时，不把默认地图试值当成各城实际表态。
        int office = x.LostPower ? 2 : x.Partial ? 1 : x.MustCountersign ? -1 : 0;
        int house = removed ? -2 : x.BillPassed ? 1 : -1;
        int rule = removed || x.Direct ? -2 : x.SpecialPermit ? 1 : x.MustCountersign ? -1 : 0;
        int events = removed || x.CityBroken ? -2 : x.CourtAccepted && !x.Frozen || x.CityDelivered ? 1 : 0;
        var duties = new CrownDuties(x.LostPower ? 12 : 4, x.Investigated ? 80 : 55,
            path.Conditions.Delivered == 1000 ? 3 : 0, x.LostPower ? 45 : 10, false, true, false);
        var final = new FinalBalance(agreement?.Board.Oswin ?? 0, agreement?.Board.Ilena ?? 0, x.Prestige,
            house, office, rule, events, removed || x.Objected || !x.Budgeted ? -3 : 2, duties,
            prior + terms + (x.Budgeted ? "核定预算照旧。" : "未批款项仍待议。"),
            agreement?.Signed == true && !x.LostPower, (removed ? 1 : 0) + (x.CityBroken ? 1 : 0));
        bool? offered = path.Campaign.Offered;
        if (path.Campaign.Acceded || path.Campaign.Retired || path.Conditions.Delegated) offered ??= false;
        // 改选以前兄妹任一人已亲历交接，且改选没有破坏它的前提。新地图不倒改旧署名的性质。
        bool? documented = null;
        if (path.Campaign.Response is { Filed: true } seen && (seen.SawRetirement || seen.SawAccession) &&
            agreement?.Compatible == true)
        {
            var first = path with { Campaign = path.Campaign with { Response = null, Restored = false } };
            documented = FinalCourse(first, original).Voluntary;
        }
        return original with { Balance = final, Offered = offered, DocumentedVoluntary = documented };
    }

    // 至少提前一个月担负末期责任。亦适用于没有发生过调卷冲突的主动路线。
    public static RoyalPressure BeforeSignature(Transition course)
    {
        var situation = course.Balance ?? Example(course.By == SignaturePath.Pressured ? 1 : 5);
        long midnight = WinterTransfer.Midnight;
        const int day = 1440;
        var duties = situation.Duties with { FinalPeriod = true, Absolute = situation.Absolute };
        var earlier = duties with { FinalPeriod = false, Absolute = false };
        var state = new RoyalPressure(midnight - 45 * day, 62, earlier)
            .AdvanceTo(midnight - 36 * day).ChangeWork("last-month", duties);
        for (int index = 0; index < situation.Blows; index++)
            state = state.AdvanceTo(midnight - (30 - 5 * index)*day).Setback("previous-" + index);
        return state.AdvanceTo(midnight);
    }

    public static RoyalPressure Study(int example)
    {
        var docket = new CrownDuties(8, 60, 0, 20, false, true, false);
        var duties = example switch
        {
            0 => docket with { Absolute = true },
            1 => docket,
            2 => docket with { Efficiency = 95, Reform = 6, Dependence = 5 },
            3 => docket with { Efficiency = 40, Dependence = 65 },
            4 => Example(0).Duties with { Absolute = true },
            5 => Example(4).Duties with { Absolute = true },
            _ => throw new ArgumentOutOfRangeException(nameof(example))
        };
        return new(0, 82, duties);
    }
}
