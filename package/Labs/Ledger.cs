using Nolan.EmpireEconomy;

namespace Nolan.Practice;

// 练习四。先用独立的逐笔算法重建余额，再从对照副本中漏记一笔，检验算法能否找到差异。
internal static class Ledger
{
    public static void Run(int period)
    {
        if (period < 1 || period > NationalEngine.Horizon) throw new ArgumentOutOfRangeException(nameof(period));
        Console.WriteLine($"\n04  第 {period} 期  ·  逐笔复算");
        var engine = new NationalEngine(Presets.All["base"]);
        if (period > 1) _ = engine.Through(period - 1).Last();
        var opening = engine.Snapshot();
        var closing = engine.Advance(period);
        var good = Replay(opening, closing.Payments);
        if (Difference(good, closing.Cash).Length != 0) throw new InvalidDataException("完整账未通过核对");

        // 故意漏掉最后一笔，余额总和依旧相同，逐户比较才会发现异常。
        var entry = closing.Payments[^1];
        var wrong = Replay(opening, closing.Payments.SkipLast(1));
        var names = Difference(wrong, closing.Cash);
        if (wrong.Values.Sum() != closing.Cash.Values.Sum() || names.Length != 2 ||
            !names.Contains(entry.From) || !names.Contains(entry.To) ||
            wrong[entry.From] - closing.Balance(entry.From) != entry.Amount ||
            closing.Balance(entry.To) - wrong.GetValueOrDefault(entry.To) != entry.Amount)
            throw new InvalidDataException("未正确定位漏记的两个账户");
        Console.WriteLine($"核对 {closing.Payments.Count:N0} 笔，所有账户相符。漏记「{entry.Reason}」后，总额仍相同。");
        Console.WriteLine($"逐户复核发现 {entry.From} 多 {entry.Amount:N2}，{entry.To} 少 {entry.Amount:N2} 洛朗。");
    }

    private static Dictionary<string, decimal> Replay(Book opening, IEnumerable<Payment> transfers)
    {
        var balances = new Dictionary<string, decimal>(opening.Cash);
        foreach (var p in transfers)
        {
            if (p.Amount <= 0 || balances.GetValueOrDefault(p.From) < p.Amount)
                throw new InvalidDataException($"付款不足或金额不合法，涉及 {p.From}");
            balances[p.From] -= p.Amount;
            balances[p.To] = balances.GetValueOrDefault(p.To) + p.Amount;
        }
        return balances;
    }

    private static string[] Difference(Dictionary<string, decimal> left, Dictionary<string, decimal> right) =>
        left.Keys.Union(right.Keys).Where(key => left.GetValueOrDefault(key) != right.GetValueOrDefault(key)).ToArray();
}
