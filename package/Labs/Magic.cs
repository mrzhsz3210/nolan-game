using Nolan.EmpireEconomy;

namespace Nolan.Practice;

// 练习一。保持订单和种子相同，只调整乙局的施术强度。
internal static class Magic
{
    private readonly record struct Result(decimal Added, decimal Focus, decimal Recovered);

    public static void Run(decimal intensity)
    {
        var orders = Presets.All["orders"];
        var extra = orders with { Labor = intensity };
        Presets.Validate(extra);
        Console.WriteLine($"\n01  铎林机械业  ·  订单意愿 {orders.Demand:F2} 倍，乙局施术强度 {intensity:F2} 倍");

        var a = new NationalEngine(orders);
        var b = new NationalEngine(extra);
        decimal left = 0, right = 0;
        int last = orders.Start + orders.Duration - 1;
        for (int month = 1; month <= last; month++)
        {
            var x = Observe(a.Advance(month));
            var y = Observe(b.Advance(month));
            if ((month < orders.Start || intensity == orders.Labor) && x != y)
                throw new InvalidDataException($"第 {month} 期的相同条件产生了差异");
            if (month < orders.Start) continue;
            left += x.Added;
            right += y.Added;
            if (month == orders.Start || month == orders.Start + 1 || month == last)
                Console.WriteLine($"第 {month} 期  增加值 {x.Added:N2} / {y.Added:N2}  下工心力 {x.Focus:P2} / {y.Focus:P2}  恢复后 {x.Recovered:P2} / {y.Recovered:P2}");
            if (intensity == 1.45m && month == orders.Start && !(y.Focus < x.Focus && y.Recovered < x.Recovered))
                throw new InvalidDataException("未重现高负荷下的跨月恢复差异");
        }

        Console.WriteLine($"{orders.Duration} 个月合计  甲 {left:N2}，乙 {right:N2}，差额 {right-left:N2} 基期洛朗");
        if (intensity == 1.45m && (left != 9_802_352.28m || right != 9_064_189.22m))
            throw new InvalidDataException("与本版种子 1028 的验收读数不同，请核对引擎与参数版本");
    }

    private static Result Observe(Book book)
    {
        var factory = book.Cities.Single(t => t.Name == "铎林").Firms[6];
        var crew = ArcanaModule.Read(book, factory);
        return new(factory.Real, crew.WorkerFocus, crew.NextFocus);
    }
}
