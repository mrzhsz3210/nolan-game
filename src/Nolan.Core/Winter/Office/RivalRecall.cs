using Nolan.Core.Winter.Politics;

namespace Nolan.Core.Winter.Office;

internal sealed partial class RivalReplay
{
    private sealed record LostSupport(int Day, string Cause, ElmOrder Recall);
    private LostSupport? _shortfall;
    private ElmOrder? _missedOrder;

    // 由地方规则试算实际能调回的人手。试算不登记回执，只有 Issue 才能入本篇。
    private int Gain(List<ElmOrder> history, ElmOrder order, ElmContestView board)
    {
        if (Find(board, order)?.Available != true) return 0;
        return ElmContest.Read(order.Day, Crown, history.Append(order), input.Start).Receipts[^1].Gain;
    }

    // 由最近一次应对向前撤去试算，直到原调令能满足实际缺口。只查本地相关的应对。
    private LostSupport Locate(ElmOrder order, long reserve)
    {
        var history = new List<ElmOrder>(_orders);
        for (int i = history.Count - 1; i >= 0; i--)
        {
            var step = history[i];
            if (step.Role != Princess || step.City != order.City) continue;
            history.RemoveAt(i);
            ElmContestView previous;
            try { previous = ElmContest.Read(order.Day, Crown, history, input.Start); }
            catch (ArgumentException) { continue; }
            if (previous.Points + Gain(history, order, previous) < reserve) continue;
            var before = ElmContest.Read(step.Day, Princess, history.Take(i), input.Start);
            var number = history.Take(i).Count(o => o.Day == step.Day && o.Role == Princess) + 1;
            return new(step.Day, $"第 {step.Day} 日第 {number} 步 · {step.City}　{Find(before, step)?.Label}", order);
        }
        return new(order.Day, $"第 {order.Day} 日 · {order.City}　御前调回联络人手", order);
    }

    private bool ReplaceRecall(ElmOrder order, ElmContestView board, ElmReceipt receipt, long reserve)
    {
        if (board.Points >= reserve) return false;
        int obtained = Gain(_orders, order, board);
        if (obtained >= receipt.Gain || board.Points + obtained >= reserve) return false;

        // 不碰原卷另有安排的城市，也不再用本次已调过的来源。不把原地与替代地的收益相加。
        var assigned = input.Original!.Where(s => s.Id.Contains(':')).Select(s => s.Id.Split(':')[0])
            .Concat(_orders.Where(o => o.Role == Crown).Select(o => o.City)).ToHashSet(StringComparer.Ordinal);
        foreach (var town in board.Cities)
        {
            if (assigned.Contains(town.Name)) continue;
            var fallback = order with { City = town.Name, Seed = 0 };
            int gain = Gain(_orders, fallback, board);
            if (gain <= obtained || gain > receipt.Gain || board.Points + gain < reserve) continue;
            Issue(fallback, Find(board, fallback)!);
            string changed = $"第 {order.Day} 日 · {order.City}的人手不足，御前改从{town.Name}调回联络人员。原地未再调人。";
            _substitutions.Add(changed);
            _history.Add(changed);
            return true;
        }
        _shortfall ??= Locate(order, reserve);
        return false;
    }

    private void MissingFunds(ElmContestView court)
    {
        if (_shortfall is not { } lost || _missedOrder == null && court.Points >= _prior!.Paid) return;
        _stage = "review";
        _change = "funds";
        _review.Add(lost.Cause + "。这次应对改变了原来可以调回的人手。");
        _review.Add($"第 {lost.Recall.Day} 日 · {lost.Recall.City}调令无法足额落实。没有合适的其他城市能接替。");
        if (_missedOrder is { } issue)
            _review.Add($"第 {issue.Day} 日 · {issue.City}的御前行动缺少经费，不能带入原来的办理结果。");
        _review.Add(!OldSignature ? "原篇只有要求，分卷后没有签约支出。相容的本人经历仍保留。" :
            court.Points < _prior!.Paid
            ? "旧约的派员费用不足。分卷后协议未成，原有退位经过如以此为条件，须本人补办。"
            : "原协议前提仍在。分卷后沿用现有协议和相容的本人经历。");
        _review.Add("可返回御前原卷，保留原有决定与收支。另开后仍扮演伊蕾娜，其他人的经历不受牵连。");
    }
}
