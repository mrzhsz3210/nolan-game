namespace Nolan.Core.Winter.Economy;

/// <summary>按人均实际可支配收入排序，跨分位时只计落在该五分位内的人口份额。</summary>
public readonly record struct IncomeBand(int Population, decimal NominalIncomePerPerson, decimal PriceIndex,
    int Overworked, int Employed)
{
    public decimal Real => NominalIncomePerPerson * 100 / PriceIndex;
}

public readonly record struct IncomeDistribution(decimal Low, decimal High, decimal Mean, decimal Overload)
{
    public decimal Gap => High - Low;

    public static IncomeDistribution Measure(IEnumerable<IncomeBand> bands)
    {
        var rows = bands.ToArray();
        foreach (var row in rows)
            if (row.Population < 0 || row.PriceIndex <= 0 || row.Overworked < 0 ||
                row.Overworked > row.Employed || row.Employed > row.Population)
                throw new ArgumentException("Invalid income group.");
        long population = rows.Sum(row => (long)row.Population);
        long employed = rows.Sum(row => (long)row.Employed);
        if (population == 0 || employed == 0)
            throw new InvalidOperationException("Population and workload observations required.");
        var ordered = rows.OrderBy(row => row.Real).ToArray();
        var income = ordered.Sum(row => row.Real * row.Population);
        var overtime = ordered.Sum(row => (decimal)row.Overworked) / employed;
        return new(Quintile(ordered), Quintile(ordered.Reverse()), income / population, overtime);

        decimal Quintile(IEnumerable<IncomeBand> source)
        {
            decimal left = population / 5m, total = 0;
            foreach (var row in source)
            {
                decimal covered = Math.Min(left, row.Population);
                total += row.Real * covered;
                left -= covered;
                if (left == 0) break;
            }
            return total * 5 / population;
        }
    }

    public Prosperity Review(Prosperity previous, bool golden, decimal? growth, IncomeDistribution? lastYear) =>
        previous.Quarter(golden, growth, lastYear?.Gap, Gap, Mean, Overload - lastYear?.Overload);
}
