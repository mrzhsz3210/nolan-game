using System.Collections.Immutable;
using Nolan.Core.Chance;
using Nolan.Core.Statuses;
using static Nolan.Core.Winter.Politics.WinterPoliticsData;

namespace Nolan.Core.Winter.Politics;

public enum FoundingPlan { Decline, Consider, Public }
public enum LeaderDisposition { Free, Retire, Arrest }
public enum PoliticalEnding { None, BanOpening, ChooseDirection, BanSequence, BanEnded, Autocracy, Abdication }
public enum GovernmentForm { SingleChamberMonarchy, ExecutiveReform, ParliamentaryMonarchy, AuthoritarianMonarchy }
public enum ExecutivePower { None, DelegatedChair, LegalHead, Sovereign }
public sealed record BanRoute(string Id, ImmutableArray<Focus> Sequence);
public sealed record ProhibitionOffer(decimal Cost, bool Available, bool Irreversible, string Warning);

/// <summary>
/// 一份合成历史中走到政治歧路时使用。冻结中的原树、当时的名册、未消费的承诺仍留在原分支。
/// 是否已出现长期高压剧情、后期交权和建党平票选择，须由对应的剧情事件显式提供。
/// </summary>
public sealed partial record RoyalPolitics
{
    private const string Founding = "found-party", Stigma = "founding-stigma", Nation = "national";
    private StatusSnapshot Status { get; init; }
    public PolicyProgram Program { get; private init; }
    public Legislature Parliament { get; private init; }
    public ImmutableDictionary<string, Council> Towns { get; private init; }
    public ChanceSnapshot Random { get; private init; }
    public FoundingPlan? FoundingChoice { get; private init; }
    internal Division? FoundingVote => Parliament.Bills.GetValueOrDefault(Founding)?.Record.LastOrDefault()?.Division;
    public bool? ClaimedCastingVote { get; private init; }
    public bool FoundingAdviceReceived { get; private init; }
    // 独立演练只记录这次争论对兄妹信任的增减，试值不写入党团关系。
    public int SiblingTrustChange => FoundingAdviceReceived && ClaimedCastingVote is bool insisted
        ? (insisted ? -2 : 2) : 0;
    public int? Retained { get; private init; }
    public PoliticalEnding Ending { get; private init; }
    public string? Direction { get; private init; }
    public LeaderDisposition? Disposition { get; private init; }
    public GovernmentForm Form { get; private init; }
    public ExecutivePower Princess { get; private init; }
    public bool Dissolved => Ending == PoliticalEnding.Autocracy;
    public bool PartyLegal(string party) => Dissolved ? party == RoyalParty :
        Parliament.House.Parties[party].History is PartyHistory.LocalOnly or PartyHistory.Represented;
    public bool ChapterClosed => Ending is PoliticalEnding.BanEnded or PoliticalEnding.Autocracy or PoliticalEnding.Abdication;
    public bool AbdicationDone => Ending == PoliticalEnding.Abdication && Program.Abdicated;
    public bool CrownReorganized => Parliament.House.RoyalParty == RoyalParty &&
        Parliament.House.Parties[RoyalParty].History is PartyHistory.LocalOnly or PartyHistory.Represented;
    public bool AutocracyPrecondition =>
        FoundingChoice == FoundingPlan.Consider || CrownReorganized || ActiveConsequences.Length > 0;
    public ImmutableArray<StatusEffect> ActiveConsequences => StatusSession.Restore(Status).Query(Nation);
    public decimal PriceOfTalk(decimal baseCost) => ModifierCalculator.Calculate("talk-fee", baseCost,
        ActiveConsequences.Concat(Parliament.ActivePenalties).SelectMany(e => e.Modifiers)).Value;
    public bool CanGovern => Ending == PoliticalEnding.None && Program.CanGovern;

    public RoyalPolitics(PolicyProgram program, Legislature parliament, ChanceSnapshot random,
        IReadOnlyDictionary<string, Council> towns)
    {
        if (!program.CanGovern || towns.Count != 20)
            throw new ArgumentException("Need regular governance in twenty cities.");
        Program = program;
        Parliament = parliament;
        Random = random;
        Towns = towns.ToImmutableDictionary();
        Princess = program.Authorized ? ExecutivePower.DelegatedChair : ExecutivePower.None;
        Status = new StatusSession([new(Stigma, "politics")], program.Minute).Capture();
    }

    public RoyalPolitics AdvanceTo(long targetMinute)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(targetMinute, Program.Minute);
        if (Ending == PoliticalEnding.ChooseDirection || ChapterClosed)
            return this;
        if (Ending == PoliticalEnding.BanOpening)
            targetMinute = Math.Min(targetMinute, Program.Minute + Program.RunningFirst!.MinutesUntilDone(true));
        if (Ending == PoliticalEnding.BanSequence)
        {
            long remaining = Program.RunningFirst!.MinutesUntilDone(true) + Program.EndingChain.Sum(f => f.WorkMinutes);
            targetMinute = Math.Min(targetMinute, checked(Program.Minute + remaining));
        }
        var program = Program.AdvanceTo(targetMinute);
        var statuses = StatusSession.Restore(Status);
        statuses.AdvanceTo(targetMinute);
        int days = checked((int)(targetMinute / PolicyProgram.Day - Program.Minute / PolicyProgram.Day));
        var book = Parliament.Advance(Parliament.Today.AddDays(days));
        var stage = Ending switch
        {
            PoliticalEnding.BanOpening when program.Crises.IsEmpty => PoliticalEnding.ChooseDirection,
            PoliticalEnding.BanSequence when program.Crises.IsEmpty => PoliticalEnding.BanEnded,
            _ when program.Abdicated => PoliticalEnding.Abdication,
            _ => Ending
        };
        var power = program.Abdicated ? ExecutivePower.Sovereign :
            Princess is ExecutivePower.Sovereign or ExecutivePower.LegalHead ? Princess :
            program.Mandated ? ExecutivePower.DelegatedChair : ExecutivePower.None;
        return this with
        {
            Program = program, Status = statuses.Capture(), Parliament = book, Ending = stage, Princess = power
        };
    }

    public RoyalPolitics Found(FoundingPlan choice, IReadOnlyDictionary<Speaker, Ballot>? votes = null)
    {
        RequireGovernance();
        if (FoundingChoice != null || !Enum.IsDefined(choice))
            throw new InvalidOperationException("This proposal has already been considered.");
        if (choice != FoundingPlan.Public)
            return this with { FoundingChoice = choice };
        ArgumentNullException.ThrowIfNull(votes);
        var session = Parliament.Session;
        var book = session != null && session.Opened.Year == Parliament.Today.Year &&
            session.Opened.Month == Parliament.Today.Month ? Parliament : Parliament.OpenRegular();
        book = book.File(Founding, "imperial", Motion.Founding).Schedule(Founding)
            .Vote(Founding, book.House.Deputies.Keys, votes);
        var result = (this with { FoundingChoice = choice, Parliament = book }).ApplyStigma(false);
        return book.Bills[Founding].Stage == ActStage.FoundingDecision ? result.Reorganize() : result;
    }

    /// <summary>演练在同一在任名册上继续办理原追加案。建党不解散议会，终局接管后不能再开会。</summary>
    internal RoyalPolitics HearRelief()
    {
        RequireGovernance();
        var book = Parliament.Session == null ? Parliament.OpenRegular() : Parliament;
        var votes = RoutineVotes.SetItem(new(RoyalParty), RoutineVotes[new(Crown)]);
        book = book.Schedule(Relief).Vote(Relief, book.House.Deputies.Keys, votes);
        return this with { Parliament = book };
    }

    internal RoyalPolitics SignRelief()
    {
        RequireGovernance();
        return this with { Parliament = Parliament.Assent(Relief) };
    }

    private void RequireFoundingTie()
    {
        RequireGovernance();
        if (ClaimedCastingVote != null || FoundingChoice != FoundingPlan.Public ||
            Parliament.Bills[Founding].Stage != ActStage.FoundingEvent)
            throw new InvalidOperationException("No unresolved founding tie.");
    }

    public RoyalPolitics HearFoundingAdvice()
    {
        RequireFoundingTie();
        if (FoundingAdviceReceived)
            throw new InvalidOperationException("The princess has already spoken.");
        return this with { FoundingAdviceReceived = true };
    }

    public RoyalPolitics ResolveFoundingTie(bool insist)
    {
        RequireFoundingTie();
        var decision = this with
        {
            ClaimedCastingVote = insist, Parliament = Parliament.SettleFoundingTie(Founding, insist)
        };
        return insist ? decision.Reorganize() : decision;
    }

    public RoyalPolitics OverrideDefeat()
    {
        RequireGovernance();
        if (FoundingChoice != FoundingPlan.Public || Parliament.Bills[Founding].Stage != ActStage.Defeated ||
            CrownReorganized)
            throw new InvalidOperationException("No new party can be forced through here.");
        return ApplyStigma(true).Reorganize();
    }

    private RoyalPolitics ApplyStigma(bool severe)
    {
        var statuses = StatusSession.Restore(Status);
        decimal penalty = severe ? .16m : .08m;
        statuses.Apply(new(new(Nation, Stigma, Founding),
        [
            new(severe ? "override" : "open", 60 * PolicyProgram.Day, penalty)
                { Modifiers = [new("talk-fee", ModifierKind.Rate, penalty)] },
            new("fading", 30 * PolicyProgram.Day, penalty / 2)
                { Modifiers = [new("talk-fee", ModifierKind.Rate, penalty / 2)] }
        ]));
        return this with { Status = statuses.Capture() };
    }

    private RoyalPolitics Reorganize()
    {
        var order = Parliament.House.Deputies.Values.Where(d => d.Party == Crown)
            .Select(d => d.Id).Order(StringComparer.Ordinal).ToImmutableArray();
        // 试排中不留任的两名议员可转党。若退出者持具名席，底层名册将注销该席。
        var transfers = new Dictionary<string, string> { ["member-36"] = "conservative", ["member-42"] = "builder" };
        var changed = Parliament.House.Reorganize(Crown, RoyalParty, Parliament.Today, Random, order, transfers);
        return this with
        {
            Parliament = Parliament.WithChamber(changed.House), Random = changed.Random, Retained = changed.Retained
        };
    }

    public bool CanDeclareSoleParty(bool prolongedBreakdown, bool turningPoint) =>
        CanGovern && AutocracyPrecondition && (prolongedBreakdown || turningPoint);

    public RoyalPolitics DeclareSoleParty(bool prolongedBreakdown, bool turningPoint, bool confirmed)
    {
        if (!confirmed || !CanDeclareSoleParty(prolongedBreakdown, turningPoint))
            throw new InvalidOperationException("The ending is not unlocked or not confirmed.");
        var current = CrownReorganized ? this : Reorganize();
        var final = current.Program.TakeOver(new("sole-party", "解散议会", 1, true), Urgency.LockedEnding);
        return current with
        {
            Ending = PoliticalEnding.Autocracy, Form = GovernmentForm.AuthoritarianMonarchy,
            Program = final.AdvanceTo(final.Minute + 1)
        };
    }

    public ProhibitionOffer PreviewBan(string id)
    {
        var house = Parliament.House;
        decimal cost = 5m + 2m * house.CountParty(id);
        bool possible = CanGovern && Program.Completed.ContainsKey(PolicyIds.BanPowers) && Parliament.Prestige >= cost &&
            house.Parties[id].History is PartyHistory.LocalOnly or PartyHistory.Represented;
        bool irreversible = id == Reform;
        return new(cost, possible, irreversible, irreversible ? "确认后将进入独立终局，不能回到常规施政。" : "");
    }

    public RoyalPolitics Ban(string id, bool confirmed)
    {
        var request = PreviewBan(id);
        if (!request.Available || request.Irreversible && !confirmed)
            throw new InvalidOperationException("Lacking authority, prestige or irreversible confirmation.");
        var next = Parliament.House.RemoveParty(id, Parliament.Today, Parliament.Today.AddMonths(2));
        var book = Parliament.PayPrestige(request.Cost).WithChamber(next);
        var towns = Towns.ToImmutableDictionary(p => p.Key, p => p.Value.Redistribute(id, "municipal-faction"));
        return this with
        {
            Parliament = book, Towns = towns,
            Ending = request.Irreversible ? PoliticalEnding.BanOpening : Ending,
            Program = request.Irreversible ? Program.TakeOver(BanOpening, Urgency.LockedEnding) : Program
        };
    }

    public RoyalPolitics ChooseDirection(string direction, LeaderDisposition disposition)
    {
        if (Ending != PoliticalEnding.ChooseDirection || !Enum.IsDefined(disposition) ||
            Disposition != null && Disposition != disposition)
            throw new InvalidOperationException("The direction cannot be changed.");
        var branch = BanRoutes.Single(route => route.Id == direction);
        return this with
        {
            Ending = PoliticalEnding.BanSequence, Direction = direction,
            Disposition = disposition, Program = Program.ChainEnding(branch.Sequence)
        };
    }

    public RoyalPolitics DecideLeader(LeaderDisposition disposition)
    {
        if (Ending != PoliticalEnding.ChooseDirection || Disposition != null || !Enum.IsDefined(disposition))
            throw new InvalidOperationException("No pending decision about the leader.");
        return this with { Disposition = disposition };
    }

    public RoyalPolitics AppointExecutive(string lawId)
    {
        RequireGovernance();
        var law = Parliament.Bills[lawId];
        if (!law.EstablishesExecutive || law.Motion != Motion.Constitution || law.Stage != ActStage.Enacted ||
            law.ApprovedCities < Legislature.RequiredApprovals || !law.Applies(Parliament.Today))
            throw new InvalidOperationException("An effective executive reform is required.");
        return this with
        {
            // 本处试排直接任命和有限行政权。设立相位本身不把内阁责任转交议会。
            Form = GovernmentForm.ExecutiveReform,
            Princess = ExecutivePower.LegalHead
        };
    }

    /// <summary>succession 表示法定交接在目标时刻生效。仅有相位或退位国策都不能证明这一事实。</summary>
    public RoyalPolitics Abdicate(bool finalEvent, bool succession) => Abdicate(finalEvent,succession,PolicyProgram.Day);

    internal RoyalPolitics Abdicate(bool finalEvent, bool succession, long duration)
    {
        RequireGovernance();
        ArgumentOutOfRangeException.ThrowIfLessThan(duration,1L);
        if (!succession)
            throw new InvalidOperationException("Abdication and accession must take effect together.");
        var plan = Program.OpenAbdication(finalEvent).TakeOver(new(PolicyIds.Abdication, "退位",duration,true),
            Urgency.LockedEnding);
        return (this with { Program = plan }).AdvanceTo(checked(plan.Minute + duration));
    }

    private void RequireGovernance()
    {
        if (!CanGovern)
            throw new InvalidOperationException("Ordinary government is unavailable.");
    }
}
