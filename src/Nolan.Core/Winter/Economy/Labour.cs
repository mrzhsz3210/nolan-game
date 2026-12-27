using System.Collections.Immutable;
using static Nolan.Core.Winter.Economy.Settlement;
using static Nolan.Core.Winter.Economy.WinterCalibration;

namespace Nolan.Core.Winter.Economy;

/// <summary>单列企业从原行业切出，行业合计不变。工作地、生计、施法资格是三套不同的分类。</summary>
public readonly record struct Employment(Industry Industry, int Ordinary, int MajorEnterprise)
{
    public int Total => Ordinary + MajorEnterprise;
}

public sealed record PopulationTable(DistrictSeed District, int Residents, int Seeking,
    ImmutableArray<Employment> Industries, ImmutableArray<int> Livelihoods)
{
    public int Employed => Industries.Sum(x => x.Total);
    public int Outside => Residents - Seeking - Employed;
    public int Farm => Industries.Take(3).Sum(x => x.Total);
    public int Industrial => Industries.Skip(3).Take(6).Sum(x => x.Total);
    public int Services => Industries.Skip(9).Sum(x => x.Total);

    public static PopulationTable Open(DistrictSeed city)
    {
        int population = city.Population;
        var labor = People(population, JobsFraction, SeekingFraction, 1 - JobsFraction - SeekingFraction);
        var sectors = People(labor[0], city.Agriculture, city.Manufacturing, 100 - city.Agriculture - city.Manufacturing);
        var cells = ImmutableArray.CreateBuilder<Employment>(16);
        var residents = new int[10];
        for (int sector = 0; sector < 3; sector++)
        {
            (int start, int count) = sector switch { 0 => (0, 3), 1 => (3, 6), _ => (9, 7) };
            var weights = IndustryWeights.AsSpan(start, count).ToArray();
            for (int i = 0; i < count; i++)
            {
                var branch = (Industry)(start + i + 1);
                if (branch == city.SpecialtyA || branch == city.SpecialtyB) weights[i] *= 3;
                if (branch == Industry.Mining && city.Name is not ("艾森格拉特" or "萨尔茨里特") ||
                    branch == Industry.ArcaneManufacture && city.Name is not ("铎林" or "维廷根"))
                    weights[i] = 0;
            }
            var people = People(sectors[sector], weights);
            for (int i = 0; i < count; i++)
            {
                var branch = (Industry)(start + i + 1);
                int firm = branch == Industry.Machinery && city.Name is "铎林" or "维廷根" or "提登明德"
                    ? people[i] / 5 : 0;
                cells.Add(new(branch, people[i] - firm, firm));
                var groups = ByIncome(branch, people[i]);
                for (int k = 0; k < groups.Length; k++) residents[k] += groups[k];
            }
        }
        return new(city, population, labor[1], cells.MoveToImmutable(), [.. residents]);
    }

    // 生计组内部分摊用于切片。工人兼营只进收入项，不在这里另加人头。
    private static ImmutableArray<int> ByIncome(Industry industry, int jobs) => industry switch
    {
        <= Industry.Forestry => People(jobs, 70, 25, 0, 0, 0, 1, 0, 0, 3, 1),
        <= Industry.Construction or Industry.Transport => People(jobs, 0, 0, 80, 0, 8, 5, 0, 0, 6, 1),
        Industry.Commerce or Industry.HouseholdServices => People(jobs, 0, 0, 0, 63, 20, 5, 0, 0, 10, 2),
        Industry.Administration => People(jobs, 0, 0, 0, 0, 0, 5, 50, 45, 0, 0),
        _ => People(jobs, 0, 0, 0, 10, 10, 62, 10, 0, 5, 3)
    };
}

public readonly record struct Qualifications(int Available, int Certified, int Recognized)
{
    public int CanServe(bool mutualRecognition) => Math.Min(Available, Certified + (mutualRecognition ? Recognized : 0));

    public Qualifications Graduate(int passed)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(passed);
        if (passed > Available - Certified - Recognized) throw new InvalidOperationException("Not enough trainees.");
        return this with { Certified = Certified + passed };
    }
}

public readonly record struct EmploymentFlow(int Residents, int JobsHere, int EmployedResidents, decimal HouseholdIncome,
    decimal PurchasesHere)
{
    /// <summary>通勤改变工作地岗位和居住地收入。消费按购买地点记录。</summary>
    public static (EmploymentFlow Home, EmploymentFlow Destination) Commute(EmploymentFlow home,
        EmploymentFlow destination, int workers, decimal wage, decimal purchasedAtWork)
    {
        Amounts(wage, purchasedAtWork);
        ArgumentOutOfRangeException.ThrowIfNegative(workers);
        if (workers > home.Residents - home.EmployedResidents) throw new InvalidOperationException("No available workers.");
        return (home with
            {
                EmployedResidents = home.EmployedResidents + workers,
                HouseholdIncome = home.HouseholdIncome + workers * wage
            },
            destination with
            {
                JobsHere = checked(destination.JobsHere + workers),
                PurchasesHere = destination.PurchasesHere + purchasedAtWork
            });
    }
}

/// <summary>月内岗位变动不等同于季度迁居。优先匹配岗位、整户住房和三个月的实际可支配收入。</summary>
public readonly record struct Migration(int SourceAfter, int DestinationAfter, int Workers, int Relatives)
{
    public int Movers => Workers + Relatives;

    public static Migration Quarter(int source, int destination, int applicants, int jobs, int housing,
        int householdSize, decimal sourceDisposable, decimal destinationDisposable,
        bool canTravel = true, bool emergencyHousing = false)
    {
        foreach (int amount in new[] { source, destination, applicants, jobs, housing })
            ArgumentOutOfRangeException.ThrowIfNegative(amount);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(householdSize);
        int slots = Math.Min(emergencyHousing ? source : source / 100, housing) / householdSize;
        int workers = canTravel && (emergencyHousing || destinationDisposable > sourceDisposable)
            ? Math.Min(slots, Math.Min(applicants, jobs)) : 0;
        int moved = workers * householdSize;
        return new(source - moved, checked(destination + moved), workers, moved - workers);
    }
}
