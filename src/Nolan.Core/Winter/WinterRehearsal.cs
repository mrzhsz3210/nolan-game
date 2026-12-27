using System.Collections.Immutable;

namespace Nolan.Core.Winter;

/// <summary>试演专用的指令清单。没有补给、票数、资格或预定的结局。</summary>
public sealed record WinterScript(string Name,ImmutableDictionary<string,string> Picks,
    bool WorkersFirst=false,bool ClientFirst=false);

public sealed record RehearsedAnswer(Role Person,int When,SceneView Scene,DecisionLine Selected);
public sealed record Rehearsal(WinterScript Script,ReliefReview Sheet,ImmutableArray<RehearsedAnswer> Record,
    ImmutableArray<string> Unused);

public sealed partial class WinterSession
{
    /// <summary>
    /// 每份演练从独立的丙组第一分钟起步。对照只保留实际答复和核账结果。
    /// 当上一项改答影响后续选择时，未生效的指令列在报告内，不能强行通过。
    /// </summary>
    public static Rehearsal Rehearse(WinterPack pack, WinterScript order)
    {
        if(order.Picks.Any(k=>!pack[k.Key].Choices.Any(x=>x.Id==k.Value)))
            throw new ArgumentException("试验单有不存在的答复。");
        var run=Create(pack,"rehearsal",2,2,order.Name);
        var steps=ImmutableArray.CreateBuilder<RehearsedAnswer>();
        var remaining=order.Picks.Keys.ToHashSet();
        void Act(Role role)
        {
            if(!run.Start(role).Accepted)throw new InvalidOperationException("无法接管 "+pack.Person(role).Name);
            for(int turn=0;run.Active!=null;turn++)
            {
                if(turn>=pack.For(role).Length || !run.Next().Accepted || run.Active is not {Pending:{ } key} now)
                    throw new InvalidOperationException("未能抵达下一场。");
                var question=WinterReading.Question(run.Facts(now),pack[key]);
                var selected=question.Choices.FirstOrDefault(c=>c.Id==order.Picks.GetValueOrDefault(key) && c.Allowed);
                if(selected!=null)remaining.Remove(key);
                else selected=question.Choices.First(c=>c.Allowed);
                var answer=run.Answer(key,selected.Id);
                if(!answer.Accepted)throw new InvalidOperationException(answer.Feedback);
                if(question.Choices.Length>1)steps.Add(new(role,now.Minute,question,selected));
            }
        }
        Act(Role.Oswin);
        if(order.WorkersFirst)Act(Role.Karla);
        if(order.ClientFirst)Act(Role.Celestin);
        Act(Role.Ilena);
        var proof=run.ReviewAid()??throw new InvalidOperationException("补发日记缺页。");
        return new(order,proof,steps.ToImmutable(),[..pack.Book.Scenes.Where(s=>remaining.Contains(s.Id)).Select(s=>s.Id)]);
    }
}
