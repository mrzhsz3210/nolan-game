using Nolan.Core.Chance;

namespace Nolan.Core.Winter.Office;

public enum Observer { Crown, House, Ministries }

/// <summary>按收件方与事实编号去重。信任只影响可裁量的人手支持，不进入线索和抽查的计算。</summary>
public sealed class OfficeTrust
{
    private readonly Dictionary<(Observer, string), long> _heard = [];
    private readonly int[] _level;
    private int _lastMonth = -1;

    public OfficeTrust(int crown = 50, int house = 50, int ministries = 50)
    {
        _level = [crown, house, ministries];
        if (_level.Any(x => x is < 0 or > 100)) throw new ArgumentOutOfRangeException(nameof(crown));
    }

    public int this[Observer group] => _level[(int)group];
    public OfficeTrust Fork()
    {
        var copy = new OfficeTrust(_level[0], _level[1], _level[2]) { _lastMonth = _lastMonth };
        foreach (var (key, minute) in _heard) copy._heard.Add(key, minute);
        return copy;
    }
    public long? HeardAt(Observer group, string fact) =>
        _heard.TryGetValue((group, fact), out long minute) ? minute : null;

    public bool Learn(Observer group, string fact, long minute, int change)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fact);
        ArgumentOutOfRangeException.ThrowIfNegative(minute);
        if (!Enum.IsDefined(group)) throw new ArgumentOutOfRangeException(nameof(group));
        if (!_heard.TryAdd((group, fact), minute)) return false;
        Adjust(group, change);
        return true;
    }

    private void Adjust(Observer group, int change) =>
        _level[(int)group] = (int)Math.Clamp((long)this[group] + change, 0, 100);

    public bool MonthEnd(int calendarMonth, int crown, int house, int ministries)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(calendarMonth);
        if (calendarMonth <= _lastMonth) return false;
        Adjust(Observer.Crown, Math.Sign(crown));
        Adjust(Observer.House, Math.Sign(house));
        Adjust(Observer.Ministries, Math.Sign(ministries));
        _lastMonth = calendarMonth;
        return true;
    }

    public bool ExtraStaff(Observer sponsor, bool available) => available && this[sponsor] >= 55;
}

public enum RegisterCause { Unresolved, Address, Neglect, Erasure }
[Flags]
public enum RecordSource
{
    None = 0, CityList = 1, Census = 2, Visit = 4, Receipt = 8, WrittenRequest = 16,
    OldRegister = 32, DeletionInstruction = 64, Treasury = 128, PayeeTrace = 256, Witness = 512,
    PriorReceipt = 1024, OverdueRecord = 2048, AddressHistory = 4096
}

public sealed record RegisterFinding(int? Eligible, int? Missing, RegisterCause Cause, bool TheftProven);

public static class RegisterReview
{
    // 统计筛查只产生调查方向。真实资格、遗漏、案由和款项流向都要另有可用材料。
    public static bool Flag(ChanceSession chance, string id, bool discrepancy, bool improved)
        => Flag(chance, id, discrepancy, improved, false, false, 100m);

    public static bool Flag(ChanceSession chance, string id, bool discrepancy, bool improved,
        bool onSite, bool staffAssigned, decimal jointEfficiency)
    {
        // 试算用的误报与漏报。投入、科研和实际办事能力分别影响质量，不能把信任直接代入。
        decimal effort = (onSite ? 8 : 0) + (staffAssigned ? 4 : 0) +
            (decimal.Clamp(jointEfficiency, 25, 175) - 100) / 10;
        decimal likelihood = discrepancy
            ? decimal.Clamp((improved ? 95 : 70) + effort, 1, 99)
            : decimal.Clamp((improved ? 3 : 15) - effort / 2, 1, 99);
        chance.TryResolve(new ChanceId(id, "screen"), likelihood, out var decision);
        return decision.Succeeded;
    }

    public static RegisterFinding Check(int actualEligibility, int received, RegisterCause actualCause,
        decimal diverted, RecordSource known)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(actualEligibility);
        ArgumentOutOfRangeException.ThrowIfNegative(received);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(received, actualEligibility);
        ArgumentOutOfRangeException.ThrowIfNegative(diverted);
        if (!Enum.IsDefined(actualCause)) throw new ArgumentOutOfRangeException(nameof(actualCause));
        bool verified = known.HasFlag(RecordSource.Census | RecordSource.CityList);
        var finding = !verified || actualEligibility == received ? RegisterCause.Unresolved : actualCause switch
        {
            RegisterCause.Address when known.HasFlag(RecordSource.Visit) ||
                                       known.HasFlag(RecordSource.OldRegister) => RegisterCause.Address,
            RegisterCause.Neglect when known.HasFlag(RecordSource.PriorReceipt | RecordSource.WrittenRequest |
                                                     RecordSource.OverdueRecord)
                => RegisterCause.Neglect,
            RegisterCause.Erasure when known.HasFlag(RecordSource.OldRegister) &&
                (known & (RecordSource.DeletionInstruction | RecordSource.Witness)) != 0
                => RegisterCause.Erasure,
            _ => RegisterCause.Unresolved
        };
        return new(verified ? actualEligibility : null, verified ? actualEligibility - received : null,
            finding, diverted > 0 && known.HasFlag(RecordSource.Treasury | RecordSource.PayeeTrace));
    }

    // 从实际获准使用的材料建立移送凭据。已知案由、住址补登委托和一般收件回单均不生成旧案证据。
    public static (Charge Charge, Proof Material) Referral(RegisterCause established, RecordSource known)
    {
        Proof material = Proof.None;
        if (established == RegisterCause.Erasure)
        {
            if (known.HasFlag(RecordSource.OldRegister)) material |= Proof.OriginalRoll;
            if (known.HasFlag(RecordSource.DeletionInstruction)) material |= Proof.DeletionOrder;
            if (known.HasFlag(RecordSource.Witness)) material |= Proof.Witness;
            return (Charge.DeletedEntries, material);
        }
        if (known.HasFlag(RecordSource.PriorReceipt | RecordSource.WrittenRequest)) material |= Proof.Receipt;
        if (known.HasFlag(RecordSource.OverdueRecord)) material |= Proof.DeadlineMissed;
        if (known.HasFlag(RecordSource.AddressHistory)) material |= Proof.Alibi;
        return (Charge.Neglect, material);
    }
}

/// <summary>专门行政策取得许可后，仍要逐项核实实际交易、交换条件、存留资料与收到原件的时点。</summary>
public sealed record ProcurementRecord(bool ActualExchange, bool ContractAwarded,
    long? PaymentSeen, long? AgreementPreserved, long? AgreementSeen)
{
    public bool PayeeKnown(long minute) => PaymentSeen is >= 0 && PaymentSeen <= minute && ContractAwarded;
    public bool ExchangeProven(AdministrativeDesk desk, string specialTask) =>
        desk.Chair && desk.FormalBreak && desk.InquiryMandate && desk.IsCompletedCrownInquiry(specialTask) &&
        ActualExchange && PayeeKnown(desk.Minute) && AgreementPreserved is >= 0 &&
        AgreementPreserved <= AgreementSeen && AgreementSeen <= desk.Minute;
}
