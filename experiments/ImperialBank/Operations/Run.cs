using System.Collections.Immutable;
using Nolan.Core.Finance;
using Nolan.Core.Winter.Economy;

namespace BankOperations;

internal sealed record Command(string Act, int? Value=null, Change[]? Changes=null);
internal sealed record BudgetVote(int Due, int Requested, int? Granted, bool Returned, int Decision, string Reason);

/// <summary>起点为 1028 年末。下面的 Month 始终指已经结清的月份。普通调节没有待答阻塞。</summary>
internal sealed record Run
{
    public FinanceParticipation Control { get; private init; } = FinanceParticipation.Unopened;
    public Mandates Orders { get; private init; } = Mandates.Initial;
    public ImmutableArray<Change> Draft { get; private init; } = [];
    public Advice Advice { get; private init; } = Advice.Empty;
    public ImmutableArray<EconomyMonth> Months { get; private init; } = [];
    public int Horizon { get; private init; } = 60;
    public ImmutableArray<BudgetVote> Votes { get; private init; } = [];
    public int Month => Months.IsEmpty ? 12 : Current.World.Month;
    public EconomyMonth Current => Months[^1];
    public FinanceMode Mode => Control.Mode ?? throw new InvalidOperationException("尚未开始。");
    public bool Finished => Month==Horizon;
    public bool Active => Control.Mode != null;
    public bool MandatoryDone => Advice.Choices.Any(x=>x.Kind==Petition.Story);
    public Petition Pending
    {
        get
        {
            if (!Active || Finished) return Petition.None;
            if (Month == 68 && !MandatoryDone) return Petition.Story;
            if (Mode != FinanceMode.Guided) return Petition.None;
            bool New(Petition k) => Advice.At(k,Month+1)==null;
            if (New(Petition.Credit) && (Current.LostDays >= .06m || Current.Fiscal is { Payable:>0 }))
                return Petition.Credit;
            if (New(Petition.Necessities) && Month%12==10 && Current.World.UnservedTons >= 15000)
                return Petition.Necessities;
            if (New(Petition.Renewal) && DueSoon >= 450000 &&
                DueSoon > (Current.World.FreeCash + Current.World.Treasury.Credit)*.45m)
                return Petition.Renewal;
            return Petition.None;
        }
    }
    public decimal DueSoon => Current.World.Debt.Series.Where(x=>x.DueMonth<=Month+3).Sum(x=>x.Principal);

    public Mandates Validate(IEnumerable<Change> edits)
    {
        var revised = Orders.Submit(Month,edits);
        var transfer = revised.Queue.FirstOrDefault(x=>x.Request.Tool==Instrument.Transfer);
        if (transfer!=null) Treasury.CheckTransfer(Current.World,Current.Treasury,transfer.Request.Value);
        return revised;
    }

    public Run Do(Command input)
    {
        var (act,value,changes)=input;
        if (!Active)
        {
            if (act!="open" || value is not (>=0 and <=2) || changes!=null)
                throw new InvalidOperationException("请先选定本次管理方式。");
            return this with { Control=Control.Select((FinanceMode)value.Value), Months=[EconomyMonth.Open()] };
        }
        if (act!="draft" && changes!=null) throw new InvalidOperationException("无效的附加条件。");
        if (act=="extend" && value==null && Month==60 && Horizon==60) return this with { Horizon=72 };
        if (Finished) throw new InvalidOperationException("当前经营期已结束。");
        if (act=="lower" && value is >=0 and <=1 && value < (int)Mode)
        {
            // 议会已通过的年度安排不可撤销。专业草案交回，未生效的手调从当前队列移出。
            return this with { Control=Control.Select((FinanceMode)value), Draft=[],
                Orders=Orders with { Queue=Orders.Queue.RemoveAll(x=>Month < x.LockedAfter) } };
        }
        if (act=="answer" && value is 0 or 1 && Pending is not Petition.None)
        {
            int until = Pending == Petition.Story ? Month+2 : Pending==Petition.Credit ? Month+6 : Month+3;
            return this with { Advice = new(Advice.Choices.Add(new(Pending,value.Value,until))) };
        }
        if (act is "tick" or "until" && value is >=1 and <=60 && Pending==Petition.None)
        {
            Run result=this;
            for(int n=0;n<value && !result.Finished && result.Pending==Petition.None;n++)
            {
                var prior=result.Current.World.WorkRisk.Phase;
                result=result.One();
                // 前台“下一决定”在全国危机初发时给一次干预机会，原来的逐月结算顺序不变。
                if(act=="until" && Mode==FinanceMode.Manual && prior!=EmergencyPhase.National &&
                    result.Current.World.WorkRisk.Phase==EmergencyPhase.National) break;
            }
            return result;
        }
        if (Mode != FinanceMode.Manual || Pending!=Petition.None)
            throw new InvalidOperationException("本阶段没有这项操作。");
        switch(act)
        {
            case "draft" when value==null && changes is {Length:>0 and <=8} && changes.All(x=>x!=null):
                Validate(changes);
                if (Draft.SequenceEqual(changes)) break;
                return this with { Draft=[..changes] };
            case "discard" when value==null && !Draft.IsEmpty: return this with { Draft=[] };
            case "issue" when value==null && !Draft.IsEmpty:
                return this with { Orders=Validate(Draft), Draft=[] };
            case "retrieve" or "recall" when value is >=0 and <=7:
                var tool=(Instrument)value;
                var queue=Orders.Withdraw(tool,Month);
                var remaining=Draft.RemoveAll(x=>x.Tool==tool);
                if(act=="retrieve")
                {
                    var signed=Orders.Queue.Single(x=>x.Request.Tool==tool && x.LockedAfter>Month);
                    remaining=remaining.Add(signed.Request);
                }
                return this with { Orders=queue, Draft=remaining };
        }
        throw new InvalidOperationException("重复操作，或条件已变化。");
    }

    private Run One()
    {
        var t=Month+1;
        var votes=Votes;
        if (t%12==11)
        {
            // 财政部以十月已收材料送审。秋粮缺口或偿息压力触发退回，不凭跨年自行生效。
            var requested = Orders.Queue.FirstOrDefault(s=>s.Request.Tool == Instrument.Year && s.Due==t+2)
                ?.Request.Value ?? Orders.Current.Year;
            bool crop = Current.World.UnservedTons>=15000;
            bool strained = Current.World.Treasury.Payable>0 ||
                Current.World.Interest * 12 + requested * Policy.Unit * 12 > Treasury.Authority - Treasury.FixedCosts;
            bool revision = crop || strained;
            votes=votes.Add(new(t+2,requested,revision?null:requested,revision,t,
                crop?"收成不足，议会要求留出余款":strained?"偿债压力上升，议会要求压减新安排":"常会通过"));
        }
        if (t%12==0 && votes[^1].Granted==null)
        {
            var last = votes[^1];
            int approved = Math.Max(4,last.Requested-2);
            votes=votes.SetItem(votes.Length-1,last with { Granted=approved, Decision=t });
        }
        var filed = Orders.Advance(t,Mode);
        if (t%12 is 11 or 0 && votes[^1] is { Granted: { } accepted } vote && vote.Decision==t)
        {
            var locked = filed.Queue.FirstOrDefault(x => x.Request.Tool==Instrument.Year && x.Due==vote.Due);
            var adopted = new Signed(new(Instrument.Year,accepted),locked?.Filed ?? t,vote.Due,vote.Due - 2);
            var revised = filed.Queue.RemoveAll(x=>x.Request.Tool==Instrument.Year && x.Due==vote.Due).Add(adopted);
            filed = filed with { Queue=[.. revised.OrderBy(x=>x.Due).ThenBy(x=>x.Request.Tool)] };
        }
        if (t%12==1 && t>13)
        {
            var grant=votes.Single(x=>x.Due==t).Granted ?? throw new InvalidOperationException("年度授权尚在审议。");
            filed=filed with { Current=(filed.Current with { Year=grant }).WithinBudget() };
        }
        var policy = Advice.Resolve(filed.Current,t);
        var settled = Current.Next(policy,Control,[.. Orders.Queue.Where(s=>s.Due==t)]);
        return this with { Orders=filed, Months=Months.Add(settled), Votes=votes };
    }
}
