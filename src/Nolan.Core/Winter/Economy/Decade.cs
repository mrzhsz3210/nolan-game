using Nolan.Core.Finance;
using static Nolan.Core.Winter.Economy.WinterCalibration;

namespace Nolan.Core.Winter.Economy;

/// <summary>单位为洛朗。中央经常实收不含融资，实际支出含利息但不含还本。后三项为年末时点数。</summary>
public sealed record DecadeLine(int Year, decimal Income, decimal Expense, decimal Cash,
    decimal Debt, decimal Due, string News);

public sealed record DecadeView(string Note, DecadeLine[] Years);

public static partial class WinterMarket
{
    /// <summary>从固定的二十城初值重算十年对照。缓存按输入隔离，返回副本，切换不影响本局和其他对照。</summary>
    public static DecadeView Decade(string mode, string shock)
    {
        var management = mode switch
        {
            "auto" => FinanceMode.Managed, "assisted" => FinanceMode.Guided, "full" => FinanceMode.Manual,
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };
        if (!Experiments.Cases.TryGetValue((management, shock), out var entry))
            throw new ArgumentOutOfRangeException(nameof(shock));
        var result = entry.Value;
        return result with { Years = [.. result.Years] };
    }

    private static class Experiments
    {
        // 只在第一次打开某一组时推演，地图刷新和反复切换不需要每帧重算 120 个月。
        internal static readonly IReadOnlyDictionary<(FinanceMode, string), Lazy<DecadeView>> Cases =
            (from mode in Enum.GetValues<FinanceMode>()
             from shock in new[] { "calm", "coal", "credit", "mixed" }
             select (mode, shock)).ToDictionary(x => x, x => new Lazy<DecadeView>(() => Simulate(x.mode, x.shock)));
    }

    private static DecadeView Simulate(FinanceMode mode, string shock)
    {
        const int first = 2 * 12 + 10; // 1030 年十月，留足两个完整财政年度作为参照。
        var events = new List<Shock>();
        if (shock is "coal" or "mixed")
            events.Add(new("ocean-delay", Hazard.Coal, first, 3, .60m));
        if (shock is "credit" or "mixed")
            events.Add(new("bank-run", Hazard.Banks, first, 3, .16m));
        if (shock == "mixed")
        {
            // 单独给出迟缴事实，既不因市场波动推定违约，也不因完全托管免掉实际清算延误。
            foreach (string town in new[] { "维廷根", "提登明德", "铎林" })
                events.Add(new($"transfer-{town}", Hazard.Payments, first + 1, 2, 1, town));
        }
        var trial = OpeningTrial([.. events]);
        var model = new EconomicRun(trial, mode);
        var state = model.Open();
        var annual = new DecadeLine[10];
        decimal potential = state.Cities.Sum(city => city.Potential.Sum());
        for (int year = 0; year < annual.Length; year++)
        {
            decimal income = 0, expense = 0, real = 0, catchup = 0, renewals = 0;
            var opening = state.Treasury;
            for (int month = 1; month <= 12; month++)
            {
                state = model.Next(state);
                income += state.OperatingIncome;
                expense += state.OutlaysPaid;
                real += state.Real;
                renewals += state.Refinanced;
                if (month == 1) catchup = state.TaxThisMonth;
            }
            var closing = state.Treasury;
            if (closing.Cash != opening.Cash + income - expense + closing.Principal - opening.Principal)
                throw new InvalidOperationException("Annual Treasury cash and debt do not reconcile.");
            decimal loss = decimal.Round((1 - real / potential) * 100, 2, MidpointRounding.ToEven);
            var news = AnnualNote(state, opening, loss, catchup, renewals, state.Month == first + 2 ? shock : "");
            annual[year] = new(Year + year, income, expense, closing.Cash, closing.Principal, closing.Payable, news);
        }

        var cause = shock switch
        {
            "coal" => "1030 年秋煤船延误，三档都要承受缺煤损失。",
            "credit" => "1030 年秋发生挤兑。",
            "mixed" => "1030 年秋缺煤、挤兑，三城迟缴至次年。",
            _ => "十年没有额外冲击，同一套获批预算由三档照常执行。"
        };
        var policy = shock is "credit" or "mixed" ? mode switch
        {
            FinanceMode.Managed => "托管缓和挤兑，仍要等实际到款。",
            FinanceMode.Guided => "宏观档可选方向，本次未追加干预。",
            _ => "全面档可调金融工具，本次未追加干预。"
        } : "";
        return new("中央实收不含借款，实付含息不含还本。产出与平年比。" + cause + policy, annual);
    }

    private static string AnnualNote(EconomyPeriod period, PublicPurse opening, decimal loss,
        decimal catchup, decimal renewals, string shock)
    {
        if (period.Treasury.Payable > 0) return "有到期款尚未支付";
        if (catchup > 0) return $"补收上年款 {catchup / 10000:0.##} 万";
        if (loss > 0)
        {
            var cause = shock switch
            {
                // 三城延付只改变中央实收和借款。减产归入当季供煤与信用冲击。
                "mixed" => "缺煤与挤兑",
                "coal" => "缺煤",
                "credit" when period.BankResponse == FinanceResponse.Background => "托管平抑挤兑",
                "credit" => "银行挤兑",
                _ => "订单恢复中"
            };
            return $"{cause}，年产出低 {loss:0.##}%";
        }
        if (period.Treasury.Principal < opening.Principal) return "归还临时借款";
        if (renewals > 0) return $"等额续债 {renewals / 10000:0.##} 万";
        return "本年如期结清";
    }
}
