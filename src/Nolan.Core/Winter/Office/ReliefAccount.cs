using Nolan.Core.Finance;

namespace Nolan.Core.Winter.Office;

/// <summary>
/// 同一笔专项转拨的去向。单位为洛朗。追回改变市库存款，只有真实补发才增加居民实收。
/// 此分账不向外部总账另收一次款。转拨、初次分发、追缴与补发的各期累计额可安全重放。
/// </summary>
public sealed record ReliefAccount
{
    public decimal Transferred { get; private init; }
    public decimal Diverted { get; private init; }
    public decimal Recovered { get; private init; }
    public decimal Delivered { get; private init; }
    public decimal Reissued { get; private init; }
    public decimal Unrecovered => Diverted - Recovered;
    public decimal AtCity => Transferred - Delivered - Unrecovered;
    public decimal HouseholdGap => Transferred - Delivered;
    public bool Distributed { get; private init; }

    public ReliefAccount Transfer(decimal amount)
    {
        if (Money.Require(amount, nameof(amount)) == 0) throw new ArgumentOutOfRangeException(nameof(amount));
        if (Transferred == amount) return this;
        if (Transferred > 0) throw new InvalidOperationException("Grant was already paid.");
        return this with { Transferred = amount };
    }

    public ReliefAccount Distribute(decimal actual, decimal diverted)
    {
        Money.Require(actual, nameof(actual));
        Money.Require(diverted, nameof(diverted));
        if (Distributed && Delivered - Reissued == actual && Diverted == diverted) return this;
        if (Distributed || Transferred == 0 || actual + diverted > Transferred)
            throw new InvalidOperationException("Invalid or duplicate initial payment.");
        return this with { Distributed = true, Delivered = actual, Diverted = diverted };
    }

    public ReliefAccount RecoverTo(decimal total)
    {
        Money.Require(total, nameof(total));
        if (total > Diverted || total < Recovered) throw new ArgumentOutOfRangeException(nameof(total));
        return this with { Recovered = total };
    }

    public ReliefAccount ReissueTo(decimal total)
    {
        Money.Require(total, nameof(total));
        if (!Distributed || total < Reissued || total - Reissued > AtCity)
            throw new InvalidOperationException("City cash does not support this payment.");
        return this with { Delivered = Delivered + (total - Reissued), Reissued = total };
    }
}
