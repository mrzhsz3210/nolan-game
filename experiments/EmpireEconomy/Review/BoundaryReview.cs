using Nolan.EmpireEconomy;

namespace Nolan.EmpireReview;

/// <summary>每座城市各一次。极限值检验边界和支付纪律，不以繁荣或衰退决定是否通过。</summary>
internal static class BoundaryReview
{
    public static void Run()
    {
        var summaries=new string[20];
        Parallel.For(0,20,new ParallelOptions{ MaxDegreeOfParallelism=2 },target =>
        {
            bool high=(target%2)==0;
            int start=target switch { <4=>1, 19=>240, _=>target*11 };
            var policy = new Policy
            {
                Target=target, Seed=1028+101*target, Start=start, Duration=target<4 || target==19 ? 240 : 24,
                Demand=high?1.6m:.6m, Labor=high?1.50m:.75m, Credit=high?0:2, Panic=high?1:0,
                Training=target%3==0?0:3, Equipment=target%3==1?0:3, RateBps=high?500:-200,
                Strike=target%3==2?0:.50m, Freight=0, Aid=high?0:2
            };
            var engine=new NationalEngine(policy);
            var prior=engine.Snapshot();
            var audit=new MonthlyAudit(prior,"边界 "+target);
            string name=prior.Cities[target].Name;
            int activeMonths=0;
            for(int month=1;month<=240;month++)
            {
                try
                {
                    var b=engine.Advance(month);
                    audit.Check(prior,b,month);
                    bool active=month>=start && month<start+policy.Duration;
                    var local=b.Cities[target];
                    decimal expect=.03m + (active ? policy.RateBps/10000m : 0);
                    if (active!=b.Active || b.State.Rate!=expect)
                        throw new InvalidDataException("利率或起止期不符");
                    if(active)
                    {
                        activeMonths++;
                        if (local.Imports!=0 || local.Exports!=0 || b.Foreign.Any(x=>x.City==target && x.Spot))
                            throw new InvalidDataException("跨城运力为零仍有跨城交货或境外现货补购");
                        if (policy.Credit==0 && b.State.LoanFlow!=0)
                            throw new InvalidDataException("授信关闭仍发新企业贷款");
                    }
                    prior=b;
                }
                catch(Exception ex)
                {
                    throw new InvalidDataException($"{name} 第 {month} 月，种子 {policy.Seed}",ex);
                }
            }
            if (activeMonths!=Math.Min(policy.Duration,241-start)) throw new InvalidDataException(name+" 期数不符");
            summaries[target]=$"{name} · 种子 {policy.Seed} · 第 {start} 期起断运 {activeMonths} 个月，末月就业 {prior.Cities.Sum(x=>x.Firms.Sum(f=>f.Jobs)):N0} 人（全国）。";
        });
        foreach(var line in summaries) Console.WriteLine(line);
        Console.WriteLine("PASS 20 个目标城，4,800 个全国月，逐城断运、信贷边界、末月施策与逐笔收付。");
    }
}
