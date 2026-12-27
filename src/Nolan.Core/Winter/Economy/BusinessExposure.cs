using System.Collections.Immutable;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Core.Winter.Economy;

/// <summary>从所属行业内切出单列企业。产出按基期就业份额换算，赫勒以下尾数留在普通企业合计。</summary>
public sealed record BranchSlice(string City, Industry Sector, string? Enterprise, Employment Employment,
    decimal Ordinary, decimal Major)
{
    public decimal Total => Ordinary + Major;

    public static BranchSlice From(DistrictPeriod city, Industry sector)
    {
        ArgumentNullException.ThrowIfNull(city);
        if (!Enum.IsDefined(sector)) throw new ArgumentOutOfRangeException(nameof(sector));
        int index = (int)sector - 1;
        string place = city.Population.District.Name;
        var workers = city.Population.Industries[index];
        decimal total = city.Potential[index];
        string? enterprise = sector != Industry.Machinery ? null : place switch
        {
            "铎林" => "铎林枪械厂", "维廷根" => "瓦尔道武器厂", "提登明德" => "提登明德船厂", _ => null
        };
        if (workers.Total < 0 || workers.MajorEnterprise < 0 || workers.MajorEnterprise > workers.Total * .20m ||
            workers.MajorEnterprise > 0 && enterprise == null)
            throw new ArgumentException("单列份额超出所属行业。");
        decimal portion = workers.Total == 0 ? 0 : decimal.Floor(total * workers.MajorEnterprise * 100 / workers.Total) / 100;
        return new(place, sector, enterprise, workers, total - portion, portion);
    }
}

public enum Portfolio { Industry, Commerce, PublicDebt, Regional }

/// <summary>每行一组实际持仓，行业占比只影响相应资产。区域合并行是其余机构的汇总。</summary>
public sealed record Lender(Portfolio Focus, decimal Industry, decimal Commerce, BankLedger Ledger);

public static class ExposureTrial
{
    public static readonly ImmutableArray<Lender> Opening =
    [
        Open(Portfolio.Industry, 7000, 2000, 1000),
        Open(Portfolio.Commerce, 2000, 7000, 1000),
        Open(Portfolio.PublicDebt, 1000, 1000, 8000),
        Open(Portfolio.Regional, 1000, 2000, 1000)
    ];

    private static Lender Open(Portfolio focus, decimal industrial, decimal commerce, decimal debt)
    {
        // 三家重点行各有资本1000，区域合并行资本400。保留正常的地方兑付准备。
        decimal assets = industrial + commerce + debt;
        return new(focus, industrial, commerce, new BankLedger(assets * .20m, industrial + commerce, debt,
            assets * 1.10m, LocalFloor: assets * .15m).Validate());
    }

    /// <summary>从本期起点按同一笔已确认的损失重算，各持有人只承担自己实际持有的份额。</summary>
    public static ImmutableArray<Lender> Apply(decimal industryLoss = 0, decimal tradeLoss = 0,
        decimal authorizedBondWriteDown = 0)
    {
        var industrial = Shares(industryLoss, b => b.Industry);
        var commercial = Shares(tradeLoss, b => b.Commerce);
        var debt = Shares(authorizedBondWriteDown, b => b.Ledger.Bonds);
        return [.. Opening.Select((bank, i) => bank with
        {
            Ledger = bank.Ledger.RecognizeLoss(industrial[i] + commercial[i]) with
                { Bonds = bank.Ledger.Bonds - debt[i] }
        })];

        static ImmutableArray<decimal> Shares(decimal loss, Func<Lender, decimal> held)
        {
            Amounts(loss);
            var weights = Opening.Select(held).ToArray();
            ArgumentOutOfRangeException.ThrowIfGreaterThan(loss, weights.Sum());
            return Split(loss, weights);
        }
    }
}
