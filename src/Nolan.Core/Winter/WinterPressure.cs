using System.Collections.Immutable;

namespace Nolan.Core.Winter;

/// <summary>下限解释只列仍须承担的责任。卸任前的读数由历史逐笔保留。</summary>
public sealed record PressureLimit(int Floor, string Hint);

/// <summary>御前实际接办的工作。积案按件计，改革先消化一部分，效率和依赖分别影响余下工作。</summary>
public sealed record CrownDuties(int Cases, int Efficiency, int Reform, int Dependence,
    bool InCrisis, bool FinalPeriod, bool Absolute)
{
    public int Work
    {
        get
        {
            if (Cases is <0 or >100 || Efficiency is <0 or >100 || Reform is <0 or >100 || Dependence is <0 or >100)
                throw new ArgumentOutOfRangeException(nameof(Cases));
            int pending = Math.Max(0, Cases - Reform);
            return Math.Min(40, (pending * (100 - Efficiency + Dependence) + 29) / 30);
        }
    }

    public PressureLimit Limit
    {
        get
        {
            int political = FinalPeriod ? 40 : 12;
            int crisis = InCrisis ? 10 : 0;
            int floor = Math.Max(FinalPeriod && Absolute ? 75 : 0, political + crisis + Work);
            string context = FinalPeriod ? "交接前最后的政治决定须由本人作出，卸任才解除。" : "仍须亲裁，交出责任后重核。";
            string office = $"积案 {Cases} 件，改革分担 {Math.Min(Reform, Cases)} 件，效率 {Efficiency}，依赖 {Dependence}。清理或交办后重核。";
            return new(floor, $"普通减压下限 {floor}。亲裁 {political}，实际工作 {Work}。" +
                (InCrisis ? "争议未解另有 10，和解后撤去。" : "") +
                (FinalPeriod && Absolute ? "绝对优势仍在，一切最后取舍都等御前裁定，至少保留 75。" : "") +
                context + office);
        }
    }
}

public sealed record PressureEntry(long Minute, string Id, string Text, int Before, int After, int Floor);

/// <summary>同一责任只守住下限。时长和强度按已经过的模拟分钟累计，阅读与重复递送不触发事件。</summary>
public sealed record RoyalPressure
{
    public long Minute { get; private init; }
    public int Value { get; private init; }
    public CrownDuties Duties { get; private init; }
    public long HighMinutes { get; private init; }
    public long Exposure { get; private init; }
    public int Setbacks { get; private init; }
    public bool Retired { get; private init; }
    public ImmutableArray<PressureEntry> History { get; private init; }
    public PressureLimit Limit => Retired ? WinterPressure.Released : Duties.Limit;
    public bool CanDelegate => !Retired && Duties.Cases > Duties.Reform && !History.Any(x => x.Id == "handoff");
    public int HighDays => (int)(HighMinutes / 1440);
    // 同样天数下，压力越高影响越大。连续受挫另计，风险不直接授予任何政治权力。
    private int Burden => Retired || Value < 70 ? 0 :
        (int)Math.Min(60, (Value-70)/2 + HighMinutes/4320 + Exposure/28800 + Setbacks*4L);
    public bool Fatigue => Burden >= 7;
    public bool Insomnia => Burden >= 16;
    public int Efficiency => 100 - Burden / 2;
    public long ReviewMinutes(int normal)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(normal);
        if (Retired) throw new InvalidOperationException("卸任后不再审阅御前公文。");
        return (100L * normal + Efficiency - 1) / Efficiency;
    }
    public string Risk => Burden >= 32 ? "异常风险高" : Burden >= 15 ? "须留意失眠和失态" : "思路清楚";
    public string Effect => Retired ? "已卸任。此前的压力仍在原卷中。" :
        $"连续高压 {HighDays} 日。{(Fatigue ? "疲惫。" : "")}{(Insomnia ? "夜间失眠。" : "")}办事效率 {Efficiency}%。{Risk}。";

    public RoyalPressure(long minute, int value, CrownDuties duties)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minute);
        if (value is <0 or >100) throw new ArgumentOutOfRangeException(nameof(value));
        Duties = duties;
        Value = Math.Max(value, duties.Limit.Floor);
        Minute = minute;
        History = [new(minute, "open", "御前分工", value, Value, duties.Limit.Floor)];
    }

    public RoyalPressure AdvanceTo(long minute)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(minute, Minute);
        if (Retired || minute == Minute) return this;
        long elapsed = minute - Minute;
        return this with
        {
            Minute = minute,
            HighMinutes = Value < 70 ? 0 : checked(HighMinutes + elapsed),
            Exposure = Value < 70 ? 0 : checked(Exposure + elapsed * (Value - 69))
        };
    }

    private RoyalPressure Change(string id, string text, int delta, CrownDuties duties, bool shock = false)
    {
        if (Retired) throw new InvalidOperationException("已经交接，不能再办理御前事务。");
        if (History.Any(entry => entry.Id == id)) return this;
        int floor = duties.Limit.Floor;
        int after = Math.Clamp(Value + delta, floor, 100);
        return this with
        {
            Value = after, Duties = duties, Setbacks = Setbacks + (shock ? 1 : 0),
            HighMinutes = after < 70 ? 0 : HighMinutes, Exposure = after < 70 ? 0 : Exposure,
            History = History.Add(new(Minute, id, text, Value, after, floor))
        };
    }

    public RoyalPressure Rest(string id) => Change("rest/" + id, "歇一晚", -12, Duties);
    public RoyalPressure Setback(string id) => Change("blow/" + id, "呈件再遭驳回", 12, Duties, true);
    public RoyalPressure ChangeWork(string id, CrownDuties actual) =>
        Change("work/" + id, "重核仍由御前承担的责任", 0, actual);

    public RoyalPressure Delegate(bool allowed)
    {
        if (!allowed || Retired) throw new InvalidOperationException("这份公文不能交办。");
        if (History.Any(entry => entry.Id == "handoff")) return this;
        if (!CanDelegate) throw new InvalidOperationException("没有仍待转交的积案。");
        return Change("handoff", "移交积案，保留本人裁定", -8, Duties with { Cases = 0 });
    }

    // 只有已具拘束力且已经生效的文书可以触发卸任。回看继续返回同一笔记录。
    public RoyalPressure Settle(RoyalDeed deed)
    {
        if (Retired || deed.Effective is not long effective || effective > Minute) return this;
        if (History[^1].Minute > effective) throw new InvalidOperationException("交接后不能追加政务记录。");
        return this with
        {
            Minute = effective, Retired = true, Value = 0, HighMinutes = 0, Exposure = 0,
            History = History.Add(new(effective, "discharge", "退位生效", Value, 0, 0))
        };
    }
}

public static partial class WinterPressure
{
    internal static readonly PressureLimit Released = new(0, "退位已经生效，御前压力不再结算。");

    public static PressureLimit Opening(bool authorized, int delegated)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(delegated);
        if (!authorized) return new(72, "普通减压下限 72。积案须亲自过问，主持敕令生效后重核。");
        return delegated switch
        {
            0 => new(24, "普通减压下限 24。仍有两组日常督办，实际交办后重核。"),
            1 => new(12, "普通减压下限 12。尚有一组日常督办，可依法交办。"),
            _ => new(0, "本次试办的两组日常督办已经移交。")
        };
    }
}
