using System.Collections.Immutable;
using Nolan.Core.Narrative;
using Nolan.Core.Rules;
using Nolan.Core.Timeline;
using static Nolan.Core.Winter.Office.AdministrativeDesk;
using static Nolan.Core.Winter.Office.ChancellorTrialData;

namespace Nolan.Core.Winter.Office;

public sealed record ChancellorProgress(int WorkDays, int TotalDays, int Question, int Answered, bool Finished,
    string[] Clauses)
{
    public long WorkMinutes { get; init; }
    public long Minute { get; init; }
    public int ActiveSlots { get; init; }
    public decimal DailyCosts { get; init; }
    public string? Version { get; init; }
}

/// <summary>一份设相国策、一张草稿、四个必答的事件。各时点按已完成的首槽工作量试排。</summary>
public sealed class ChancellorDraft
{
    public const int TotalDays = 70;
    public const decimal PrimaryCost = .02m, SecondaryCost = .01m;
    public static ImmutableArray<int> EventDays { get; } = [10, 25, 40, 55];
    private const string Points = "political";
    private const decimal OpeningBalance = 20;
    private readonly bool _coalition;
    private readonly ActiveCost _daily;
    private EventTimeline _clock;
    private NarrativeSession _story;
    private RuleSession _ledger;
    private ImmutableArray<string> _draft = [];
    private static readonly ReformChoice[][] Questions =
    [
        [new("appoint", "皇帝直接任命"), new("elect", "由中央议会选举"), new("nominate", "皇帝提名，议会确认")],
        [new("limited", "限定日常行政范围"), new("executive", "掌行政实权，部分重大事项副署"), new("responsible", "政府向议会负责")],
        [new("direct", "皇帝直接罢免"), new("report", "说明理由、呈告议会并交接"), new("confirm", "由皇帝提出，议会确认")],
        [new("both", "允许兼任"), new("leave", "登基即卸任宰相"), new("interim", "暂时兼任三十天")]
    ];

    private static string Id(ChancellorTerms terms, int index) => Questions[index][index switch
    {
        0 => (int)terms.Selection,
        1 => (int)terms.Authority,
        2 => (int)terms.Removal,
        _ => (int)terms.Succession
    }].Id;
    private static string Definition(ImmutableArray<string> prefix) => "draft-" + string.Join('-', prefix);

    // 从整套可送审的文本反推每一步选项。无对应成案的前缀根本不会入队。
    private IEnumerable<ChoiceDefinition> Build(ImmutableArray<string> prefix, ChancellorTerms[] legal)
    {
        int n = prefix.Length;
        if (n == Questions.Length) yield break;
        var options = Questions[n].Where(option => legal.Any(t => Id(t, n) == option.Id)).ToArray();
        yield return new(Definition(prefix), true, true,
            [.. options.Select(option => new ChoiceOption(option.Id, true, [new("clauses", 1)]))]);
        foreach (var option in options)
            foreach (var child in Build(prefix.Add(option.Id), [.. legal.Where(t => Id(t, n) == option.Id)]))
                yield return child;
    }

    public ChancellorDraft(bool coalitionAvailable = true)
    {
        _coalition = coalitionAvailable;
        _clock = new(Opening);
        for (int i = 0; i < EventDays.Length; i++)
            _clock.Schedule(new($"clause-{i + 1}", Opening + EventDays[i] * Day, i + 1, true));
        _clock.Schedule(new("draft-complete", EndAt, 5));
        _ledger = new([new(Points, OpeningBalance)], Opening);
        _daily = new(new(Points, Upkeep: PrimaryCost, PeriodMinutes: Day), Opening);
        var legal = WinterConstitutions.Versions.Select(v => v.Terms).Where(t => t.Compatible(_coalition)).ToArray();
        _story = new("winter-amendment", "oswin", new Dictionary<string, int> { ["clauses"] = 0 },
            Build([], legal), []);
    }

    public ChancellorDraft Fork()
    {
        var copy = (ChancellorDraft)MemberwiseClone();
        copy._clock = new(_clock.Snapshot);
        copy._story = NarrativeSession.Restore(_story.Capture());
        copy._ledger = RuleSession.Restore(_ledger.Capture());
        return copy;
    }

    public long Minute => _clock.Snapshot.CurrentMinute;
    public long EndAt => Opening + TotalDays * Day;
    public bool Finished => Minute == EndAt;
    public bool Submitted { get; private set; }
    public ChoicePrompt? Waiting => _story.Query().Pending;
    public int Answered => _draft.Length;
    public ChancellorTerms? Final => Answered != Questions.Length ? null :
        WinterConstitutions.Versions.Select(v => v.Terms).Single(t =>
            _draft.Select((id, index) => id == Id(t, index)).All(matches => matches));

    private ReformChoice Choice(string id, int index)
    {
        var choice = Questions[index].Single(c => c.Id == id);
        return id == "responsible" && _draft[0] == "appoint"
            ? choice with { Label = "取得党团支持，政府向议会负责" } : choice;
    }

    public ReformChoice[] Options => Waiting is { } prompt
        ? [.. prompt.OptionIds.Select(id => Choice(id, Answered))] : [];

    public ChancellorProgress Read() => new((int)((Minute - Opening) / Day), TotalDays,
        Waiting == null ? 0 : Answered + 1, Answered, Finished,
        [.. _draft.Select((id, i) => Choice(id, i).Label)])
    {
        WorkMinutes = Minute - Opening,
        Minute = Minute,
        ActiveSlots = Finished ? 0 : 1,
        DailyCosts = OpeningBalance - _ledger.Capture().Balances[Points],
        Version = Final?.Version
    };

    public void AdvanceTo(long target)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(target, Minute);
        if (Finished || Waiting != null) return;
        foreach (var item in _clock.AdvanceTo(Math.Min(target, EndAt)))
        {
            if (item.RequiresChoice)
                Require(_story.Offer(Definition(_draft), item.InstanceId) == ChoiceResult.Accepted);
            else
                Require(item.InstanceId == "draft-complete" && Final != null);
        }
        Require(_ledger.AdvanceTo(Minute, [_daily], SettlementOrder.GrowthFirst).Success);
    }

    public bool Answer(Executive actor, string instance, string option)
    {
        if (actor != Executive.Emperor || Waiting is not { } prompt ||
            _story.Choose(prompt.DefinitionId, instance, option) != ChoiceResult.Accepted) return false;
        Require(_clock.TryConfirmChoice(instance));
        _draft = _draft.Add(option);
        Require(_story.Capture().Metrics["clauses"] == Answered);
        return true;
    }

    public ChancellorAmendment? Submit(bool emperor, bool writtenPermission = false)
    {
        if (!Finished || Submitted || Final == null) return null;
        var proposal = new ChancellorAmendment(Final, _coalition, true, Minute);
        if (!proposal.Submit(emperor, writtenPermission)) return null;
        Submitted = true;
        return proposal;
    }
}
