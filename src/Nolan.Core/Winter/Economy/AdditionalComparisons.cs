using Nolan.Core.Finance;
using static Nolan.Core.Winter.Economy.WinterCalibration;

namespace Nolan.Core.Winter.Economy;

/// <summary>工钱、人口、交割与持仓的独立对照。样本和参数只在本次试算中使用。</summary>
public static partial class WinterMarket
{
    public static string[] AdditionalComparisons()
    {
        var log = new Timesheet(24, 22, 2, Made: 110, Rejected: 5);
        decimal shift = log.Pay(PayBasis.Shift, DailyPay);
        var first = new IncomeYear(Livelihood.Smallholder)
            .Record(new("harvest", 10, Livelihood.Smallholder, 60))
            .Record(new("store", 11, Livelihood.IndustrialWorker, shift)).Close(12);
        var next = first.Record(new("harvest-2", 22, Livelihood.Smallholder, 15))
            .Record(new("store-2", 23, Livelihood.IndustrialWorker, shift)).Close(24);

        var source = new ResidentBook(new(2000, 7000, 1000), new(5001, 3001, 1998));
        var mix = Settlement.People(Cities.Single(c => c.Name == "白榆").Population, 57.7m, 42, .3m);
        var elm = new ResidentBook(new(45000, 120000, 20000), new(mix[0], mix[1], mix[2]));
        var move = Migration.Quarter(source.Ages.Total, elm.Ages.Total, 50, 50, 150, 3, 64, 70);
        var (from, to) = source.MoveTo(elm, move, new(40, 50, 9));
        var births = new PopulationEntry("recorded", Births: 5, Deaths: new(0, 0, 2), CameOfAge: 4,
            OriginChange: new(2, 1, 0));
        var year = to.Apply(births).Apply(births);

        CorridorInput usual = new();
        var clear = Corridors(usual);
        var frozen = Corridors(usual with { UpperFrozen = true });
        var waiting = Corridors(usual with { GrainRiverBlocked = true });
        var station = Corridors(usual with { CapitalRail = 0 });
        var before = Corridors(usual with { OreLine = OreLinePhase.AwaitingInspection });
        var after = Corridors(usual with { OreLine = OreLinePhase.Open });

        var model = new EconomicRun(OpeningTrial(), FinanceMode.Managed);
        var baseline = model.Open();
        var city = baseline.Cities.Single(c => c.Population.District.Name == "白榆");
        var index = baseline.Cities.IndexOf(city);
        var repriced = city with { Prices = city.Prices with { Heating = 120, Services = 120 } };
        var regular = model.Next(baseline).Cities[index];
        var higher = model.Next(baseline with { Cities = baseline.Cities.SetItem(index, repriced) }).Cities[index];
        var firms = baseline.Cities.Select(c => BranchSlice.From(c, Industry.Machinery))
            .Where(item => item.Enterprise != null).ToArray();
        var factory = firms.Single(f => f.City == "铎林");
        var loss = ExposureTrial.Apply(industryLoss: 1100);
        decimal Hit(Portfolio focus) => loss.Single(b => b.Focus == focus).Ledger.Impairment;
        static string Job(IncomeYear book) => book.Primary == Livelihood.Smallholder ? "家庭经营农户" : "产业与运输工人";
        return
        [
            $"同停两天，各领多少\n试约排{log.Scheduled}班，开工{log.Worked}班。月薪24洛朗，停工照付一半，可领{log.Pay(PayBasis.Monthly, 24, .5m):0.##}洛朗。" +
                $"临工每班一洛朗，实领{shift}。计件工交{log.Made}件，退回{log.Rejected}件，每件合格品付20赫勒，实领{log.Pay(PayBasis.Piece, .20m):0.##}洛朗。",
            $"农闲去仓场做工\n白榆同一人两年都在十一月领{shift}洛朗。第一年种田挣{first.InMonth(10)}，年末列{Job(first)}。" +
                $"次年田里只挣{next.InMonth(22)}，复核最近十二个月后列{Job(next)}。头年十一月仍记工钱{next.InMonth(11)}，人头只计一次。",
            $"迁来的人，年末怎样核对\n试算迁出地一万人，受季度上限约束，{move.Workers}名工人带{move.Relatives}名家属迁入白榆。" +
                $"两地各有{from.Ages.Total}、{to.Ages.Total}人。白榆年内出生5人、死亡2人，年末再汇总同一回执，仍为{year.Ages.Total}人。",
            $"粮车到了魏登哈芬\n科恩费尔德的粮经陆路到河港，再沿瓦尔道河送货。通航时交足{clear.GrainRiver.Delivered}批。" +
                $"水路中断后，{waiting.GrainWaiting}批仍在港，白榆平原与下河互助调粮{waiting.Food.Mutual}批，收货地还缺{waiting.Food.Shortage}批。",
            $"铎林等的是哪一班车\n商行借{station.Borrowed:0.##}洛朗补齐定金，提登明德到煤{station.Coal!.AtPort}批。维廷根收{station.Wit}批，洛维恩自用{station.Capital}批。" +
                $"换装中断时车站积压{station.WaitingAtCapital}批，铎林只收{station.Dolin}批。恢复后铎林收{clear.Dolin}批。",
            $"封冻后仍能发出的板材\n施瓦茨坦分送两张订单。上河封冻，米伦施泰因仍经铁路收{frozen.TimberRail.Delivered}批，" +
                $"下河船坞经水路收到的板材却从{clear.TimberRiver.Delivered}批降至{frozen.TimberRiver.Delivered}批。两处合计还缺{frozen.TimberMissing}批。",
            $"铁矿铁路只差最后验收\n艾森格拉特至铎林开局仅有老路，可运{clear.Ore.Delivered}批。桥段合格、全线尚待验收时，铁路运了{before.Ore.Primary}批。" +
                $"验收后铁路运{after.Ore.Primary}批，老路补{after.Ore.Detour}批，百批总运费{after.Ore.Freight:0.##}洛朗。",
            $"单列工厂会增加全城产出吗\n试算单列{firms.Length}家重点企业。{factory.Enterprise}从本城同行业划出{factory.Employment.MajorEnterprise}人，" +
                $"按就业份额划出基期产出{factory.Major:0.##}洛朗。加回普通企业{factory.Ordinary:0.##}洛朗，该行业仍合计{factory.Total:0.##}洛朗。",
            $"同一笔工场坏账\n工业贷款确认损失1100洛朗。按各自持仓，工业行承担{Hit(Portfolio.Industry)}，商贸行{Hit(Portfolio.Commerce)}，" +
                $"公债行{Hit(Portfolio.PublicDebt)}，其余银行合计{Hit(Portfolio.Regional)}。三家重点行里，仍能正常扩贷的有{loss.Count(b => b.Focus != Portfolio.Regional && b.Ledger.Ready)}家。",
            $"货量不变，涨价后谁多收税\n白榆一月工日和实际产出不变，计税货物与服务的成交价提高20%。市库工商税费从{regular.SourcesYtd.Commerce:0.##}增至{higher.SourcesYtd.Commerce:0.##}洛朗，" +
                $"田亩地税仍为{higher.SourcesYtd.Land:0.##}。今年核定上缴仍是{higher.Levy.Due:0.##}洛朗，本年实收留到次年核税。"
        ];
    }
}
