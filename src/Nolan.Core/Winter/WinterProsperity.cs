using Nolan.Core.Winter.Economy;
using Nolan.Core.Winter.Politics;
using static Nolan.Core.Winter.WinterTime;

namespace Nolan.Core.Winter;

public sealed record SeasonSurvey(int Season,string Method,decimal Base,decimal Output,
    IncomeDistribution Income,decimal? ComparedWith,bool Complete)
{
    public decimal? Growth=>ComparedWith is >0?Output/ComparedWith.Value-1m:null;
}
public sealed record NationReview(string Current,string Id,SeasonSurvey[] Data,IncomeDistribution Prior,
    int Population,int Cities);

// 清册和百户工钱都不能推断全国。以统计试卷的 1028 年四季实值作分母，另给二十城一年的用工输入。
// 试算用指数代替币值，各组按实际人口切分。缺少一项同比时不能沿用上一季的证据凑数。
public static class WinterProsperity
{
    public static NationReview Observe(params string[] choices)
    {
        if(choices.Length>4)throw new ArgumentException("本页再看四季。");
        var start=Days(10101);
        var series=WinterMarket.Statistics(0,start,receivedDay:Days(1204));
        var old=Sample(100,200,8);
        var stage=new Prosperity();
        var badge=new ProsperitySpirit().Observe(At(301),true,true,false);
        var rows=new List<SeasonSurvey>();
        foreach(var choice in choices)
        {
            int q=rows.Count;
            var (title,rate,low,high,strain,known)=choice switch
            {
                "rush"=>("集中赶工",1.05m,96,212,13,true),
                "more"=>("增雇换班",1.05m,108,202,6,true),
                "slow"=>("订单收缩",1.02m,96,212,13,true),
                "gap"=>("缺同期数",1.05m,96,212,13,false),
                _=>throw new ArgumentException("没有这份用工试卷。")
            };
            var past=series.Curve.Skip(q*3).Take(3).Sum(a=>a.Real);
            var now=Sample(low,high,strain);
            var line=new SeasonSurvey(q+1,title,past,past*rate,now,known?past:null,known);
            stage=now.Review(stage,true,line.Growth,known?old:null);
            int minute=(Epoch.AddMonths(15+q*3).DayNumber-Epoch.DayNumber)*Day;
            badge=badge.Observe(minute,true,true,stage.Gilded);
            rows.Add(line);
        }
        return new(badge.Current!.StageId,badge.Current.SourceId,rows.ToArray(),old,
            WinterCalibration.Cities.Sum(t=>t.Population),WinterCalibration.Cities.Length);
    }

    private static IncomeDistribution Sample(decimal low,decimal high,int strain)
    {
        var samples=new List<IncomeBand>();
        foreach(var city in WinterCalibration.Cities)
        {
            int quarter=city.Population/4;
            void Band(int people,decimal wage)
            {
                int employed=people*6/10;
                samples.Add(new(people,wage,100,employed*strain/100,employed));
            }
            Band(quarter,low);
            Band(city.Population-2*quarter,150);
            Band(quarter,high);
        }
        return IncomeDistribution.Measure(samples);
    }
}
