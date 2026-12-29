using System.Collections.Immutable;
using Nolan.Core.Winter.Economy;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Macro;

internal sealed class Households
{
    private readonly City _city;
    private readonly Lane[] _lanes = new Lane[32];
    private readonly record struct Lane(decimal Pay, decimal Needs, decimal Missing, decimal Withdraw,
        decimal Deposit, decimal CashGap, Basket Mix);

    public decimal Eligible { get; }
    public Households(City city)
    {
        _city = city;
        for (int i = 0; i < _lanes.Length; i++)
        {
            var s = city.Sectors[i / 2];
            bool casual = i % 2 == 0;
            var pay = casual ? s.TemporaryPay : s.Payroll - s.TemporaryPay;
            var group = s.Branch switch
            {
                <= Industry.Forestry => casual ? Livelihood.Farmhand : Livelihood.Smallholder,
                <= Industry.Construction or Industry.Transport => Livelihood.IndustrialWorker,
                Industry.Commerce or Industry.HouseholdServices => Livelihood.Clerk,
                _ => Livelihood.Professional
            };
            var mix = Basket.Weights(group);
            decimal normal = casual ? s.StandardTemporary : Post(s.StandardFixed * .93m);
            decimal index = city.Prices.Index(mix);
            decimal need = Post(normal * index / 100);
            // 未到的食品占该篮子的食品部分。先扣实物不足，再看能否付得起剩下的那一份。
            decimal missing = Math.Min(need, Post(normal * mix.Food * city.Prices.Food * city.FoodLoss / 10000));
            decimal gap = need - missing - pay;
            decimal withdraw = Math.Min(Math.Max(0, gap), city.Deposits[i]);
            decimal deposit = Math.Min(Math.Max(0, -gap), Math.Max(0, normal - city.Deposits[i]));
            var unfunded = Math.Max(0, gap - withdraw);
            _lanes[i] = new(pay, need, missing, withdraw, deposit, unfunded, mix);
            Eligible += unfunded;
        }
    }

    public City Close(Plan p, decimal aid)
    {
        if (aid < 0 || aid > Eligible) throw new ArgumentOutOfRangeException(nameof(aid));
        var shares = aid == 0 ? default : Split(aid, _lanes.Select(l => l.CashGap).ToArray());
        decimal saved = 0, withdrawn = 0, need = 0, missing = 0, unmet = 0, pay = 0, retail = 0;
        decimal excess = 0;
        var salesByType = new decimal[5];
        var couldNotPay = new decimal[5];
        var books = ImmutableArray.CreateBuilder<decimal>(32);
        for (int i = 0; i < _lanes.Length; i++)
        {
            var row = _lanes[i];
            decimal grant = aid == 0 ? 0 : shares[i];
            decimal unpaid = row.CashGap - grant;
            if (unpaid < 0) throw new InvalidOperationException("Payment exceeds verified gap.");
            var spent = row.Needs - row.Missing - unpaid;
            if (row.Needs > row.Missing)
            {
                // 对照组按当期各项账单比例试分，不替代生活组将来的实际小票。
                var w = row.Mix;
                var b = _city.Prices;
                decimal[] weights = [w.Food*b.Food*(1-_city.FoodLoss), w.Housing*b.Housing,
                    w.Heating*b.Heating, w.Clothing*b.Clothing,w.Services*b.Services];
                var bought = Split(spent, weights);
                var missed = Split(unpaid, weights);
                for (int k=0;k<5;k++)
                {
                    salesByType[k] += bought[k];
                    couldNotPay[k] += missed[k];
                }
            }
            retail += spent;
            saved += row.Deposit;
            withdrawn += row.Withdraw;
            pay += row.Pay;
            need += row.Needs;
            missing += row.Missing;
            unmet += unpaid + row.Missing;
            books.Add(_city.Deposits[i] + row.Deposit - row.Withdraw);
            excess += row.Pay + grant + row.Withdraw - spent - row.Deposit;
        }
        if (pay + aid + withdrawn != retail + saved + excess || excess < 0 || retail + unmet != need)
            throw new InvalidOperationException("Household settlement mismatch.");
        var deposits = books.MoveToImmutable();
        var lines = ImmutableArray.CreateBuilder<Reorder>(5);
        var basket = _city.Prices;
        decimal[] indices = [basket.Food,basket.Housing,basket.Heating,basket.Clothing,basket.Services];
        for (int k=0;k<5;k++)
        {
            var shop = _city.Counters.IsEmpty ? new Shop(_city.Name,(Counter)k) : _city.Counters[k].Next;
            var ticket = new Purchase(_city.Name,shop.Month+1,(Counter)k,indices[k],salesByType[k],
                salesByType[k],0,0,couldNotPay[k],k==0 ? missing : 0);
            lines.Add(shop.Close(ticket,1));
        }
        var counters = lines.MoveToImmutable();
        var target = counters.Sum(x=>x.RealSales+x.CannotAfford);
        decimal commercial = target==0 ? 1 : 1-p.Feedback*(1-counters.Sum(x=>x.Funded)/target);
        return _city with
        {
            Deposits = deposits, Savings = deposits.Sum(), Income = pay, Needs = need, Unmet = unmet,
            Given = aid, Retail = retail, NetSaved = saved - withdrawn, Withdrew = withdrawn,
            Reserve = excess, MissingGoods = missing,
            Counters = counters, NextOrder = commercial,
            GoodsOrder = counters[(int)Counter.Goods].Signal(p.Feedback),
            FoodOrder = counters[(int)Counter.Food].Signal(p.Feedback),
            ServiceOrder = counters[(int)Counter.Services].Signal(p.Feedback),
            Stability = Prices.Stability(retail / need, _city.Normal, (.80m + .01m * _city.OpenedPlaces)),
            Risk = _city.Risk.Review(new(_city.LocalLoss, 0))
        };
    }
}
