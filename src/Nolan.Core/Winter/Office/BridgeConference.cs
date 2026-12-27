using System.Collections.Immutable;
using Nolan.Core.Narrative;
using Nolan.Core.Timeline;
using static Nolan.Core.Winter.Office.AdministrativeDesk;
using static Nolan.Core.Winter.Office.ChancellorTrialData;

namespace Nolan.Core.Winter.Office;

public sealed record BridgeShare(string City, int Amount, bool Agreed, bool Consent, int Paid);

/// <summary>前篇已批联合筹资方向。此次只议一座桥。中央承诺、三城意思、实到金额和工程条件分开核对。</summary>
public sealed class BridgeConference
{
    public const string Topic = "conference";
    private const string Prompt = "bridge-budget";
    public static long OpeningAt => DecreeSession.At(new(1033, 11, 1)) + 9 * 60;
    public static long IssueAt => OpeningAt + 21L * Day;
    public static long CompletionAt => OpeningAt + 22L * Day;
    public static ImmutableArray<string> Cities { get; } = ["艾森格拉特", "朗根塔尔", "铎林"];
    private AdministrativeDesk _desk;
    private Cabinet _meeting;
    private EventTimeline _timeline;
    private NarrativeSession _story;
    private OfficeDossier _file;

    public BridgeConference()
    {
        _desk = new([
            new("chair", Day, [], [], Cost: 1),
            new("budget", 19L * Day, [Ministry.Finance], ["chair"], Cost: 1),
            new("survey", 12L * Day, [Ministry.Works], ["chair"], Cost: 1),
            new(Topic, 2L * Day, [], ["budget", "survey"], Cost: 1) { Project = "bridge" }
        ], 12, minute: OpeningAt);
        _desk.SetAuthority(true);
        Require(_desk.EstablishWorks() && _desk.Start("chair") == OfficeBlock.None);
        _meeting = new([
            new(Agenda.AdditionalBudget, Proposal.MoreFunding, Ministry.Finance, 2L * Day, Confirm: true,
                Escalation: Referral.Budget) { Project = "bridge", FromNode = Topic }
        ], [.. Cities, "矿业代表"]);
        _meeting.HandOver(_desk.Mandate);
        _meeting.AdvanceTo(OpeningAt);
        Require(_meeting.Convene(Sitting.Standing, true));
        _timeline = new(OpeningAt);
        _timeline.Schedule(new("open", OpeningAt + Day, 1));
        _timeline.Schedule(new("joint", OpeningAt + 20L * Day, 2));
        _timeline.Schedule(new(Prompt, IssueAt, 3, true));
        _timeline.Schedule(new("file", CompletionAt, 4));
        _story = new("bridge", "irena", new Dictionary<string, int>(), [
            new(Prompt, true, true, [new("finance", true, []), new("cities", true, [])])
        ], []);
        _file = new("irena", [
            new("finance", "财政部三城预算并列表", "irena", CompletionAt, CompletionAt, RecordSource.None),
            new("cities", "三城自报出资意向书", "irena", CompletionAt, CompletionAt, RecordSource.None)
        ]);
    }

    public BridgeConference Fork()
    {
        var copy = (BridgeConference)MemberwiseClone();
        copy._desk = _desk.Fork();
        copy._meeting = _meeting.Fork();
        copy._timeline = new(_timeline.Snapshot);
        copy._story = NarrativeSession.Restore(_story.Capture());
        copy._file = _file.Fork();
        return copy;
    }

    public long Minute => _desk.Minute;
    public decimal RemainingPoints => _desk.PoliticalPoints;
    public decimal WorkMinutes => _desk.WorkMinutes(Topic);
    public int ChairAvailable => _desk.ChairVacancies;
    public long? Completed(string node) => _desk.CompletedAt(node);
    public bool Waiting => _story.Query().Pending != null;
    public string? Decision { get; private set; }
    public Presentation? Report => _meeting.Presentations.SingleOrDefault();
    public OrderState Status => _meeting.State(Agenda.AdditionalBudget);
    public long? DueAt => _meeting.Item(Agenda.AdditionalBudget)?.DueAt;
    public ImmutableArray<BridgeShare> Shares { get; private set; } = [];
    public int CentralPaid { get; private set; }
    public bool LocalAgreement => Shares.Length == 3 && Shares.All(s => s.Agreed && s.Consent);
    public bool ReadyForWorks => LocalAgreement && Shares.All(s => s.Paid >= s.Amount) &&
        Status == OrderState.Completed && CentralPaid == 60;

    public void AdvanceTo(long target)
    {
        foreach (var item in _timeline.AdvanceTo(target))
        {
            Move(item.DueMinute);
            switch (item.InstanceId)
            {
                case "open":
                    Require(_meeting.Convene(Sitting.Council, true));
                    Require(_desk.Start("budget") == OfficeBlock.None && _desk.Start("survey") == OfficeBlock.None);
                    break;
                case "joint":
                    Require(_desk.Start(Topic) == OfficeBlock.None && _meeting.Convene(Sitting.Enlarged, true, true));
                    break;
                case Prompt:
                    Require(_story.Offer(Prompt, item.InstanceId) == ChoiceResult.Accepted);
                    break;
                case "file":
                    Require(Decision != null && _file.Receive(Decision, Minute, _desk.Mandate));
                    Require(_meeting.IssueFromNode(Proposal.MoreFunding, _desk, false, false));
                    break;
            }
        }
        Move(_timeline.Snapshot.CurrentMinute);
    }

    private void Move(long target)
    {
        _desk.AdvanceTo(target);
        _meeting.AdvanceTo(target);
    }

    public bool Answer(Executive actor, string choice)
    {
        if (actor != Executive.Princess || Decision != null ||
            _story.Choose(Prompt, Prompt, choice) != ChoiceResult.Accepted) return false;
        Require(_timeline.TryConfirmChoice(Prompt));
        Decision = choice;
        return true;
    }

    public bool Present() => Decision != null && _file.HasOriginal(Decision) &&
        _meeting.Present(_desk.Mandate, [Agenda.AdditionalBudget], Agenda.AdditionalBudget, _file);

    public bool RegisterShares(IEnumerable<BridgeShare> shares)
    {
        if (Report == null || !Shares.IsEmpty) return false;
        var signed = shares.ToImmutableArray();
        if (signed.Length != 3 || !Cities.ToHashSet().SetEquals(signed.Select(s => s.City)) ||
            signed.Any(s => s.Amount is <= 0 or > 40 || s.Paid < 0 || s.Paid > s.Amount ||
                (!s.Agreed || !s.Consent) && s.Paid != 0) || signed.Sum(s => s.Amount) != 40) return false;
        Shares = signed;
        return true;
    }

    public bool Authorize(bool approved) => LocalAgreement && approved &&
        _meeting.ResolveReferral(Agenda.AdditionalBudget, true, true) &&
        _meeting.Confirm(Agenda.AdditionalBudget, true);

    public bool Transfer(int available)
    {
        if (available <= 0 || Status != OrderState.Completed || CentralPaid == 60) return false;
        CentralPaid += Math.Min(60 - CentralPaid, available);
        return true;
    }
}
