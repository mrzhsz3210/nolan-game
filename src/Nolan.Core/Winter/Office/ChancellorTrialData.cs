using Nolan.Core.Assembly;
using static Nolan.Core.Winter.Office.AdministrativeDesk;

namespace Nolan.Core.Winter.Office;

/// <summary>以 1034 年的合成试案衔接后续冬赈。表决日期、条款、出席名单与代价均为对照输入。</summary>
public static class ChancellorTrialData
{
    public static long Opening => DecreeSession.At(new(1034, 2, 15)) + 9 * 60;
    public static long PolicyStart => DecreeSession.At(new(1035, 9, 22)) + 9 * 60;
    public static ChancellorTerms Usual => new(SelectionClause.Confirmed, AuthorityClause.Executive,
        RemovalClause.Confirm, SuccessionClause.Leave);

    public static AssemblyRoster House { get; } = new(Enumerable.Range(1, 46).Select(i =>
        new AssemblySeat($"seat-{i:00}", i > 44 ? SeatKind.NamedLife :
            i is 19 or 26 or 34 or 41 ? SeatKind.Reserved : SeatKind.Ordinary, $"member-{i:00}")));

    public static AssemblyAttendance Present(int count) => House.CheckAttendance(
        Enumerable.Range(1, count).Select(i => $"member-{i:00}"));

    public static ChancellorAmendment Passed(ChancellorTerms? terms = null, bool speaker = true)
    {
        var vote = new ChancellorAmendment(terms ?? Usual, true, speaker, Opening);
        Require(vote.Submit(true) && vote.Vote(Present(24), 12, 11));
        return vote;
    }

    public static void Cities(ChancellorAmendment vote, bool suspendSeven)
    {
        // 洛维恩和另十二城赞成。六城反对或停会，白榆的正式投票留给玩家。
        for (int id = 0; id < ChancellorAmendment.CityCount; id++)
        {
            if (id == ChancellorAmendment.WhiteElm) continue;
            vote.AdvanceTo(vote.Minute + 10 * 60);
            if (id >= 14 && suspendSeven) Require(vote.SetCity(id, true, true));
            else
            {
                if (id == 2) Require(vote.SetCity(id, true, false));
                Require(vote.DecideCity(id, id < 14 ? 53 : 40, id < 14 ? 40 : 51));
                if (id == 1) Require(vote.SetCity(id, true, true));
            }
        }
        if (suspendSeven) Require(vote.SetCity(ChancellorAmendment.WhiteElm, true, true));
        vote.AdvanceTo(vote.Minute + 360);
    }

    public static ChancellorAmendment Ready(bool suspended = false, bool speaker = true)
    {
        var vote = Passed(speaker: speaker);
        if (speaker) Require(vote.AddressConflict(SpeakerAction.Withdraw));
        Cities(vote, suspended);
        return vote;
    }

    public static ChancellorTenure Government(ChancellorAmendment vote)
    {
        if (!vote.InForce) throw new InvalidOperationException("相位尚未生效。");
        var court = Administration(vote.Effective!.Value, vote.IsSpeaker, vote.Conflict);
        return ChancellorTenure.Begin(vote, court)!;
    }

    internal static DecreeSession Administration(long minute, bool speaker, SpeakerAction? conflict = null)
    {
        var desk = new AdministrativeDesk([], 20, minute: minute);
        desk.SetAuthority(true);
        var ministry = new Cabinet([
            new(Agenda.Relief, Proposal.LedgerFirst, Ministry.Relief, 10L * Day, Confirm: true,
                PoliticalEvidence: true) { Project = "winter-review" },
            new(Agenda.Relief, Proposal.AidFirst, Ministry.Finance, 10L * Day, Confirm: true)
        ], []);
        ministry.AdvanceTo(minute);
        var papers = new OfficeDossier("irena", [
            new("register", "冬赈旧册", "irena", minute, minute, RecordSource.CityList)
        ]);
        Require(papers.Receive("register", minute, desk.Mandate));
        var politics = new OfficePolitics();
        politics.IntroduceTension(new(1032, 11, 1), true);
        politics.BeginCaution(new(1033, 2, 1), true);
        var trust = new OfficeTrust();
        if (conflict == SpeakerAction.Preside) trust.Learn(Observer.House, "preside", minute, -3);
        if (conflict == SpeakerAction.SpeakAndLeave) trust.Learn(Observer.House, "recuse", minute, 1);
        return new DecreeSession(desk, ministry, papers, politics, trust, new(speaker, true, true, true), 75);
    }

    public static ChancellorTenure Seated(ChancellorTerms? terms = null, bool speaker = true, bool promise = true)
    {
        var vote = Passed(terms, speaker);
        if (speaker) Require(vote.AddressConflict(SpeakerAction.Withdraw));
        Cities(vote, false);
        if (promise) Require(vote.Negotiate(CityApproach.Promise, true));
        else
        {
            // 供无承诺底档使用。选择一份游说成功的未判定样本。
            vote = LobbySample(vote, true);
        }
        Require(vote.DecideWhiteElm());
        vote.AdvanceTo(vote.Minute + 360);
        Require(vote.Sign() && vote.Seal() && vote.Promulgate(vote.Minute + 3L * Day));
        vote.AdvanceTo(vote.Effective!.Value);
        return Government(vote);
    }

    internal static ChancellorAmendment LobbySample(ChancellorAmendment before, bool success)
    {
        for (ulong seed = 0; seed < 128; seed++)
        {
            var trial = before.Fork(seed);
            Require(trial.Negotiate(CityApproach.Lobby, true));
            if ((trial.WhiteElmYes > 50) == success) return trial;
        }
        throw new InvalidOperationException("试算种子中没有所需样本。");
    }

    public static ChancellorDocument ReadyDocument(bool joint = false, int priorExpenditure = 0,
        decimal cash = ChancellorDocument.Grant, ChancellorTenure? office = null, bool present = true)
    {
        var document = new ChancellorDocument(office ?? Seated(), PolicyStart, joint, cash,
            priorExpenditure: priorExpenditure);
        document.AdvanceTo(document.CompletedAt);
        if (present) Require(document.Present());
        return document;
    }

    internal static ChancellorDocument ResponseSample(ChancellorDocument before, bool signs)
    {
        for (ulong seed = 0; seed < 128; seed++)
        {
            var trial = before.Fork(seed);
            Require(trial.SystemReview(ResponseMode.Contested));
            if ((trial.Stage == DocumentStep.Authorized) == signs) return trial;
        }
        throw new InvalidOperationException("试算种子中没有所需样本。");
    }

    internal static void Require(bool accepted)
    {
        if (!accepted) throw new InvalidOperationException("试验步骤缺少前置。");
    }
}
