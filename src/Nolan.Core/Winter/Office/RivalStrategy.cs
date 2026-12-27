using Nolan.Core.Winter.Politics;

namespace Nolan.Core.Winter.Office;

internal sealed partial class RivalReplay
{
    // 只读公主能看到的地方诉求、领先方、来访与可办清单。不看精确扇区、另一方费用和未送达的决定。
    private bool PrincessInitiative(int day)
    {
        var board = At(day, Princess);
        int reserve = input.Style switch
        {
            0 => Math.Min(input.Start.IlenaPoints / 2, Math.Max(0, input.Start.IlenaPoints - 4)),
            1 => input.Start.IlenaPoints >= 8 ? 4 : 0,
            _ => 0
        };
        if (board.Points < reserve + 4) return false;
        int last = _orders.FindLastIndex(o => o.Role == Princess);
        var known = _orders.Skip(last + 1).Where(o => o.Role == Crown && o.Id is "envoy" or "local")
            .Select(o => o.City).ToHashSet(StringComparer.Ordinal);
        var visited = _orders.Where(o => o.Role == Princess).Select(o => o.City).ToHashSet(StringComparer.Ordinal);
        bool elmNotice = _orders.Any(o => o.Role == SystemEvent && o.City == "白榆" && o.Id is "kept" or "broken");

        int Priority(ElmTown city)
        {
            // 正常档首日先守铎林的遗属申诉。激进档优先回应已经看到的御前行动。
            if (_round == 0 && input.Style < 2 && city.Name == "铎林") return 1000;
            int score = known.Contains(city.Name) ? input.Style * 40 : 0;
            if (city.Lead != Princess) score += city.Lead == "Neutral" ? 16 : 12;
            if (!visited.Contains(city.Name)) score += 10;
            if (city.Name == "白榆" && elmNotice) score += 6;
            if (city.Name is "铎林" or "洛维恩") score += 3;
            return score;
        }

        foreach (var town in board.Cities.OrderByDescending(Priority))
        {
            bool local = input.Style == 2 || input.Style == 1 && _round > 0 && known.Contains(town.Name);
            var action = town.Moves.Where(m => m.Available && m.Cost <= board.Points - reserve &&
                    (m.Id == "envoy" || local && m.Id == "local"))
                .OrderByDescending(m => m.Id == "local").FirstOrDefault();
            if (action == null) continue;
            Issue(new(day, Princess, town.Name, action.Id), action);
            _round++;
            break;
        }
        return true;
    }

    // 只可替代“争取本城”这一手段，不替换履约、施压、调回人手或法定命令。
    // 合办至少六点，来访只费四点。若会挡住已记载的后续来访或调回，宁可保留未能办理的记录。
    private bool Substitute(ElmOrder order, ElmContestView board, ReadOnlySpan<ElmOrder> future, long reserve)
    {
        var town = board.Cities.Single(c => c.Name == order.City);
        var fallback = town.Moves.Single(m => m.Id == "envoy");
        bool safe = order.Id == "local" && fallback.Available && board.Points >= fallback.Cost + reserve;
        foreach (var next in future)
        {
            if ((long)next.Day - order.Day >= 7) break;
            if (next.City == order.City && next.Id is "envoy" or "draw") safe = false;
        }
        string prefix = $"第 {order.Day} 日 · {order.City}　";
        if (safe)
        {
            Issue(order with { Id = "envoy", Seed = 0 }, fallback);
            string notice = prefix + "本地合办条件已变。御前改派代表来访，仍争取本城。";
            _substitutions.Add(notice);
            _history.Add(notice);
        }
        else
        {
            string notice = prefix + "御前原安排受阻，未擅改原意，也未另付费用。";
            _substitutions.Add(notice);
            _history.Add(notice);
        }
        return safe;
    }
}
