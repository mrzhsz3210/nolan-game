using System.Collections.Immutable;

namespace Nolan.Core.Winter.Politics;

/// <summary>只用于排期复核。将所有能取得的加速、赠送进度和直接完成按最有利的条件一次计入。</summary>
public sealed record FastestFocus(Focus Node, decimal MaximumSpeed, long MaximumBonusMinutes = 0,
    long EarliestStart = 0, bool MayCompleteInstantly = false);

public sealed record HorizonBound(long CriticalPath, long BothSlots, long LastPlayableMinute)
{
    public long EarliestPossibleMinute => Math.Max(CriticalPath, BothSlots);
    public bool ProvenUnreachable => EarliestPossibleMinute > LastPlayableMinute;
}

/// <summary>
/// 只计算终点实际依赖的必经节点，忽略无关支线。关键路径允许无限并行，总工作量还假定从开局就有两个槽。
/// 这种乐观下界仍跨过截止日才算证明不可达。若未跨过，不能据此宣布一定能到达。
/// 路线择一的内容应逐条提供其必要前置，不能把互斥的工期直接相加。
/// </summary>
public static class PolicyHorizon
{
    public static HorizonBound Verify(IEnumerable<FastestFocus> branch, string target, long lastMinute)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(lastMinute);
        var byId = branch.ToImmutableDictionary(f => f.Node.Id);
        var current = new HashSet<string>(StringComparer.Ordinal);
        var finished = new Dictionary<string, long>(StringComparer.Ordinal);
        decimal totalMinutes = 0;
        long Visit(string id)
        {
            if (finished.TryGetValue(id, out var end))
                return end;
            if (!byId.TryGetValue(id, out var task) || !current.Add(id))
                throw new ArgumentException("Missing or cyclic prerequisites.");
            task.Node.Check();
            if (task.MaximumSpeed <= 0 || task.MaximumBonusMinutes < 0 || task.EarliestStart < 0)
                throw new ArgumentOutOfRangeException(nameof(branch));
            long start = task.EarliestStart;
            foreach (var parent in task.Node.Requires)
                start = Math.Max(start, Visit(parent));
            decimal work = task.MayCompleteInstantly ? 0m :
                Math.Max(0, task.Node.WorkMinutes - task.MaximumBonusMinutes) / task.MaximumSpeed;
            totalMinutes += work;
            end = checked(start + (long)decimal.Ceiling(work));
            finished.Add(id, end);
            current.Remove(id);
            return end;
        }
        long critical = Visit(target);
        if (finished.Keys.Any(id => byId[id].Node.Excludes.Any(finished.ContainsKey)))
            throw new ArgumentException("Supply a compatible branch for each route.");
        return new(critical, (long)decimal.Ceiling(totalMinutes / 1.5m), lastMinute);
    }
}
