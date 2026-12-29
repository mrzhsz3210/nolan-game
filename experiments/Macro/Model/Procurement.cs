using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Macro;

public enum Supplier { Both, Dolin, Witting }

/// <summary>次年公共建设预算中的同一批机具。半年 27 万已在原有采购与预算内。</summary>
public sealed record Tender(Supplier Choice)
{
    public const int First = 43; // 1031 年 7 月
    public const decimal Half = 22500m;
    public decimal Dolin => Choice switch { Supplier.Dolin => 2*Half, Supplier.Witting => 0, _ => Half };
    public decimal Witting => 2*Half-Dolin;
    public decimal Assigned(string town) => town switch { "铎林" => Dolin, "维廷根" => Witting, _ => 0 };
    public State Sign(State june)
    {
        var authorized = WinterCalibration.OpeningTrial().Authorized.Lines[BudgetItem.Works].Original;
        if (!Enum.IsDefined(Choice) || june.Month != First-1 || june.Trial.Draft == null ||
            june.Tender != null || june.Treasury.Payable > 0 || 2*Half > Period(authorized,7))
            throw new InvalidOperationException("The planned transfer needs the June invitation.");
        return june with { Tender = this };
    }

    public static bool Active(int period) => period >= First && period < First+6;

    // 按上期生效的成交价将转单折回常月工作量。报价含五成中间投入，期限内不再重复扣工程款。
    public decimal Delta(string city, int t, decimal standard, decimal index)
    {
        if (!Active(t) || city is not ("铎林" or "维廷根")) return 0;
        return (Assigned(city)-Half) * 100m / index / (1.5m * standard);
    }
}

public sealed record MunicipalResult(string City, decimal MoreOrders, decimal Days, int Casual, int Short,
    decimal Payroll, decimal Receipts,
    decimal NextDue, decimal NextPaid, decimal NextBorrowed, decimal NextInterest, decimal FinalCash);

public sealed record Award(Tender Tender, MunicipalResult Dolin, MunicipalResult Witting, decimal CentralExpense,
    decimal NextCentralReceipts, decimal NextCentralFree, decimal HouseholdGap)
{
    public static Award Follow(Empire model, State june, Supplier split)
    {
        var tender = new Tender(split);
        var current = tender.Sign(june);
        var july = model.Next(current);
        decimal expense = 0, unmet = 0, receipts = 0;
        for (int i=0;i<6;i++)
        {
            current = i==0 ? july : model.Next(current);
            expense += current.Spending;
            unmet += current.Gap;
            foreach(var name in new[]{"铎林","维廷根"})
            {
                var sector = current.At(name).Sectors[(int)Industry.Machinery-1];
                if (sector.Revenue < tender.Assigned(name) || sector.Orders != sector.Delivered)
                    throw new InvalidOperationException("Public order exceeds actual supply.");
            }
        }
        var december = current;
        for (int i=0;i<12;i++) { current=model.Next(current); receipts+=current.Received; }
        return new(tender,Town("铎林"),Town("维廷根"),expense,receipts,current.FreeCash,unmet);

        MunicipalResult Town(string name)
        {
            var city = july.At(name);
            var final = current.At(name);
            var factory = city.Sectors[(int)Industry.Machinery-1];
            var casual = PayrollBand.From(factory).Where(g => g.Temporary).ToArray();
            return new(name,(tender.Assigned(name)-Nolan.Macro.Tender.Half)*6,city.TempDays,
                casual.Sum(x=>x.Workers),casual.Where(x=>x.DaysEach<22).Sum(x=>x.Workers),
                factory.Payroll,december.At(name).RevenueYear,
                final.Levy.Due,final.Levy.Paid,final.DrawnYtd,final.InterestYtd,final.Purse.Cash);
        }
    }
}
