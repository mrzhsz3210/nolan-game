using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Nolan.Core.Winter.Office;
using Nolan.Core.Winter.Politics;

namespace Nolan.Core.Winter;

// 按发生日保存亲自下达的指令。对手从同一份起点复演，不能把两篇末日余额或系统的旧行动装进新篇。
public sealed record AnotherReply(int Day=0,bool Closing=false,bool Filed=false,bool SawRetirement=false)
{
    public bool SawAccession {get;init;}
    public ImmutableArray<RivalStep> Steps {get;init;}=[];
}
public sealed record PoliticalRun
{
    public ImmutableArray<RivalStep> Court {get;init;}=[];
    public AnotherReply? Response {get;init;}
    // null 为尚未亲答。已作的选择不能在重放、换人查看或完成交接时更改。
    public bool? Offered {get;init;}
    public bool Acceded {get;init;}
    public bool Retired {get;init;}
    public bool Restored {get;init;}
    [JsonIgnore] internal bool Empty=>Court.IsEmpty && Response==null && !Retired && !Restored && !Acceded && Offered==null;
    internal bool Extends(PoliticalRun old)
    {
        if(Court.IsDefault || old.Acceded&&!Acceded || old.Offered.HasValue && Offered!=old.Offered || old.Retired&&!Retired || old.Restored&&!Restored ||
           !old.Court.SequenceEqual(Court.Take(old.Court.Length)))return false;
        if(old.Response is not {} before)return true;
        return Response is {} now && !now.Steps.IsDefault && now.Day>=before.Day &&
            (!before.Closing || now.Closing) && (!before.Filed || now.Filed) &&
            before.SawAccession==now.SawAccession && before.SawRetirement==now.SawRetirement && before.Steps.SequenceEqual(now.Steps.Take(before.Steps.Length));
    }
}

public sealed partial record HearingPath
{
    public PoliticalRun Campaign {get;init;}=new();
    [JsonIgnore] public bool ReplayingCities=>Campaign.Response is {Filed:false};
    [JsonIgnore] public bool DueToday=>!InHearing && !IsFamily && Conditions.Promised &&
        RawDocket() is {Phase:3,Stage:"terms",CityDelivered:false};
    [JsonIgnore] public bool WaitingForTerms=>Decisions.Contains("second") && Campaign.Response==null &&
        !InHearing && !IsFamily && RawDocket().Stage=="authority" && !CityTable().Closed;
    [JsonIgnore] public bool NeedsOwnSignature=>Campaign.Response is {Filed:true} && !Campaign.Restored && CityTable().MustReplay;
    private ElmConflictView RawDocket()
    {
        if(IsFamily || Phase<14)throw new InvalidOperationException("家属只能查阅公开声明。");
        return WinterOffice.ElmConflict(ConflictInput(),Decisions.ToArray());
    }
    private static int Elapsed(ElmConflictView x)
    {
        if(x.TakeoverAt==null)throw new InvalidOperationException("相抵的文书还没有到齐。");
        return (int)(((x.WithdrawalAt??x.Minute)-x.TakeoverAt.Value)/1440);
    }
    [JsonIgnore] public int FinalDay=>Elapsed(RawDocket());

    private IEnumerable<ElmOrder> KnownEvents(ElmConflictView x,int day)
    {
        // 阶段公文只在实际收到以后影响市议会。重走时不把后来的答复提早交给本篇。
        if(day>=1 && x.AdministrativeAction is "chair" or "cabinet")
            yield return new(1,"System","洛维恩","cabinet");
        if(day>=14 && x.CourtAccepted)yield return new(14,"System","铎林","court");
        if(day>=21 && (Decisions.Contains("reserve") || Decisions.Contains("judicial")))
            yield return new(21,"System","铎林",Decisions.Contains("reserve")?"oswin":"ilena");
        int date=x.Promised?35:41;
        if(day>=date && x.CityDelivered)yield return new(date,"System","白榆","kept");
        if(day>=42 && x.CityBroken)yield return new(42,"System","白榆","broken");
    }

    private ElmRivalView Evaluate(ElmConflictView x,bool original=false)
    {
        var answer=original?null:Campaign.Response;
        int today=answer?.Day??Elapsed(x);
        var start=new ElmContestStart(20,20,!x.LostPower,Conditions.Deferral,Conditions.Delivered,Conditions.Promised);
        var input=new ElmRivalInput(today,answer?.Closing??x.Settled,start,Conditions.Style,
            answer==null?null:Campaign.Court.ToArray(),answer?.SawRetirement??Campaign.Retired,x.SealAt.HasValue,
            KnownEvents(x,today).ToArray(),OriginalEvents:answer==null?null:KnownEvents(x,Elapsed(x)).ToArray());
        return WinterOffice.Rival(input,(answer?.Steps??Campaign.Court).ToArray());
    }
    public ElmRivalView CityTable()=>Evaluate(RawDocket());

    private ElmConflictView WithCampaign(ElmConflictView state)
    {
        // 本篇尚在追溯的日子，不能用较早的余额覆盖已经入卷的正式收支。
        var active=Evaluate(state,ReplayingCities);
        var available=state.Points-active.OswinSpent;
        if(available<0)throw new InvalidDataException("不能另领一笔地方交涉费。");
        var accounts=state.Accounts.ToArray();
        accounts[4]=$"御前政治点 {available:0.##}，另送表耗 {state.CityCosts}，威望 {state.Prestige}";
        string[] notice=active.Closed?active.Papers:[];
        return state with {
            Points=available,Documents=[..state.Documents,..notice],
            Accounts=[..accounts,$"争取各城净耗 {active.OswinSpent} 点，已含协议 {active.Paid} 点"],
            Positions=[..state.Positions,$"地方倾向 · 御前 {active.Board.Oswin} 城，公主 {active.Board.Ilena} 城，中立 {active.Board.Neutral} 城"]
        };
    }

    public HearingPath LocalAct(string id,ulong seed=0)
    {
        var view=CityTable();
        if(DueToday)throw new InvalidOperationException("请先在原案办理今天到期的白榆费用核对表。");
        if(id=="restore" || Viewer!=view.Viewer || view.Closed || !view.Choices.Any(c=>c.Id==id))
            throw new InvalidOperationException("这一步需要本人持有相应职权、余款和回函。");
        var instruction=new RivalStep(view.Board.Day,id,seed);
        var next=Campaign.Response is {} r?
            Campaign with{Response=r with{Steps=r.Steps.Add(instruction)}}:
            Campaign with{Court=Campaign.Court.Add(instruction)};
        var update=this with {Campaign=next};
        var checkedView=update.CityTable();
        if(checkedView.Closed && next.Response is {} reply)
            update=update with{Campaign=next with{Response=reply with{Filed=true}}};
        return update;
    }

    public HearingPath Reconsider()
    {
        if(Viewer!=Role.Ilena || Campaign.Response!=null || !RawDocket().Closed || !CityTable().Closed)
            throw new InvalidOperationException("须在原案办结后，由伊蕾娜本人回到两令收齐之时。");
        return this with{Campaign=Campaign with{Response=new(SawRetirement:Campaign.Retired){SawAccession=Campaign.Acceded}}};
    }
    public HearingPath CityDay(int day)
    {
        if(Viewer!=Role.Ilena || Campaign.Response is not {Closing:false,Filed:false} current ||
            day<=current.Day || day>FinalDay)throw new InvalidOperationException("不能跳过撤令之后的答复。");
        return this with {Campaign=Campaign with{Response=current with{Day=day}}};
    }
    public HearingPath ConcludeCities()
    {
        if(Viewer!=Role.Ilena || Campaign.Response is not {Closing:false,Filed:false} current ||
            current.Day!=FinalDay)throw new InvalidOperationException("此刻还没有收到最后一封回函。");
        return this with {Campaign=Campaign with {Response=current with{Closing=true}}};
    }
    public HearingPath RecordAccession()
    {
        if(Viewer!=Role.Ilena || !RawDocket().Closed || ReplayingCities || Campaign.Acceded)
            throw new InvalidOperationException("须等伊蕾娜本篇确实走到继位。");
        return this with{Campaign=Campaign with{Acceded=true}};
    }
    public HearingPath RecordTransfer()
    {
        if(Viewer!=Role.Oswin || !RawDocket().Closed || Conditions.Delegated || ReplayingCities ||
           Campaign.Retired && !NeedsOwnSignature)
            throw new InvalidOperationException("须由奥斯温本人重新走到退位书生效。");
        return this with{Campaign=Campaign.Retired?Campaign with{Restored=true}:Campaign with{Retired=true}};
    }

    private void ValidateCities(ElmConflictView x)
    {
        static bool Bad(ImmutableArray<RivalStep> steps,int end)=>steps.IsDefault || steps.Length>400 ||
            steps.Any(s=>s==null || string.IsNullOrWhiteSpace(s.Id) || s.Id.Length>64 || s.Day<0 || s.Day>end) ||
            !steps.SequenceEqual(steps.OrderBy(s=>s.Day));
        if(Campaign==null || Campaign.Court.IsDefault || Campaign.Acceded && !x.Closed || (Campaign.Offered.HasValue || Campaign.Retired) && (Conditions.Delegated || !x.Closed) ||
           Campaign.Restored && (!Campaign.Retired || Campaign.Response is not {Filed:true}))
            throw new InvalidDataException("个人交接记录不符。");
        if(!x.Frozen)
        {
            if(Campaign.Response!=null || !Campaign.Court.IsEmpty)throw new InvalidDataException("两令尚未同收。");
            return;
        }
        int end=Elapsed(x);
        if(Bad(Campaign.Court,end))throw new InvalidDataException("御前出访日期不符。");
        var first=Evaluate(x,true);
        if(!first.Closed && x.Settled && x.Stage!="authority" || first.Closed&&!x.Settled ||
           x.Points<first.OswinSpent)throw new InvalidDataException("未核妥交接条件。");
        if(Campaign.Response is not {} answer)return;
        if(!x.Closed || !first.Closed || answer.SawAccession && !Campaign.Acceded && Parent==0 || answer.SawRetirement && !Campaign.Retired || answer.Day<0 || answer.Day>end || answer.Closing && end!=answer.Day ||
            Bad(answer.Steps,answer.Day) || answer.Steps.Any(s=>s.Id=="restore"))throw new InvalidDataException("另篇答复日期不符。");
        var review=Evaluate(x);
        if(answer.Filed!=review.Closed || review.Forked && Parent==0 || Campaign.Restored&&!review.MustReplay ||
           x.Points<review.OswinSpent)
            throw new InvalidDataException("另卷复核记录不符。");
    }
}

public sealed partial record HearingArchive
{
    public HearingArchive PoliticalDecision(string id,ulong seed=0)
    {
        if(id=="restore" && Live.Viewer==Role.Ilena && Live.ReplayingCities &&
            Live.CityTable() is {MustRestoreOriginal:true,NeedsReview:true})
        {
            var old=Live with{Campaign=Live.Campaign with{Response=null},Viewer=Role.Oswin};
            old.Check(Current-1);
            return this with{Books=Books.SetItem(Current-1,old)};
        }
        var changed=Live.LocalAct(id,seed);
        if(!changed.CityTable().Forked)return Update(changed);
        if(id!="branch" || !Live.CityTable().NeedsReview)
            throw new InvalidOperationException("请先复核会改变的原件。");
        // 在作答前另开，旧卷留在原来的结局。两份卷共用先前实际完成的决定。
        // 查验、案卷送达、赔偿的依据未变，本案按同一指令重算，交接和协议另计。
        var original=Live with{Campaign=Live.Campaign with{Response=null}};
        var branch=changed with{Parent=Current,Campaign=changed.Campaign with{Acceded=false,Response=changed.Campaign.Response! with{SawAccession=false}},Note=Live.CityTable().MustRestoreOriginal?"伊蕾娜改调地方人手":"伊蕾娜改答交接条件"};
        branch.Check(Books.Length);
        return (this with{Books=Books.SetItem(Current-1,original)}).Append(branch);
    }
}
