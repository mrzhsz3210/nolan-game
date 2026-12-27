using Nolan.Core.Winter.Office;
using static Nolan.Core.Winter.Office.ChancellorTrialData;

internal static partial class Program
{
    private static void DraftBlocks()
    {
        var focus = new ChancellorDraft();
        var start = focus.Read();
        Check(start is { WorkDays: 0, ActiveSlots: 1, DailyCosts: 0, Question: 0, Answered: 0, Finished: false });
        Check(focus.Final == null && focus.Submit(true) == null && !focus.Answer(Executive.Emperor, "clause-1", "appoint"));
        focus.AdvanceTo(Opening + Days(10) - 1);
        Check(focus.Read() is { WorkDays: 9, DailyCosts: .18m, Question: 0 });
        string[] choices = ["nominate", "executive", "confirm", "leave"];
        foreach (int i in Enumerable.Range(0, 4))
        {
            focus.AdvanceTo(focus.EndAt + Days(1));
            var waiting = focus.Read();
            Check(waiting.Question == i + 1 && waiting.ActiveSlots == 1 && waiting.Answered == i);
            Check(waiting.WorkMinutes == Days(ChancellorDraft.EventDays[i]));
            Check(waiting.DailyCosts == .02m * waiting.WorkDays && waiting.Version == null);
            var id = focus.Waiting!.InstanceId;
            Check(!focus.Answer(Executive.Princess, id, choices[i]));
            Check(!focus.Answer(Executive.Emperor, "stale", choices[i]) && !focus.Answer(Executive.Emperor, id, "skip"));
            focus.AdvanceTo(long.MaxValue);
            Check(focus.Minute == waiting.Minute && focus.Answered == i && focus.Read().DailyCosts == waiting.DailyCosts);
            Check(focus.Answer(Executive.Emperor, id, choices[i]));
            var done = focus.Read();
            Check(done.ActiveSlots == 1 && !done.Finished && done.Answered == i + 1 && done.Question == 0);
            Check(done.WorkMinutes == waiting.WorkMinutes && done.DailyCosts == waiting.DailyCosts);
            Check(!focus.Answer(Executive.Emperor, id, choices[i]) && focus.Submit(true) == null);
        }
        Check(focus.Final == Usual && focus.Minute == Opening + Days(55) && focus.Read().Clauses.Length == 4);
        focus.AdvanceTo(focus.EndAt - 1);
        Check(focus.Submit(true) == null && !focus.Finished && focus.Read().DailyCosts == 1.38m);
        focus.AdvanceTo(focus.EndAt + Days(12));
        Check(focus.Read() is { ActiveSlots: 0, WorkDays: 70, Finished: true, DailyCosts: 1.40m, Answered: 4 });
        Check(!focus.Submitted && focus.Minute == focus.EndAt && focus.Submit(false) == null);
        var proposal = focus.Submit(false, true)!;
        Check(focus.Submitted && focus.Submit(true) == null && proposal.Decision == CentralDecision.Waiting);
        Check(proposal.Terms == focus.Final && proposal.Minute == focus.EndAt && !proposal.InForce);
        Check(proposal.Vote(Present(24), 12, 11) && proposal.AddressConflict(SpeakerAction.Withdraw));
        Cities(proposal, false);
        Check(proposal.Approvals == 13 && !proposal.Sign() && !proposal.InForce);
        var princess = proposal.Fork();
        Check(!princess.DecideCity(1, 10, 90) && princess.Terms == focus.Final);
        Check(princess.Negotiate(CityApproach.Promise, true) && princess.DecideWhiteElm());
        Check(princess.Approvals == 14 && !princess.Sign() && !princess.DecideWhiteElm());
        princess.AdvanceTo(princess.Minute + 360);
        Check(princess.Sign() && princess.Seal() && princess.Promulgate(princess.Minute + Days(3)));
        princess.AdvanceTo(princess.Effective!.Value - 1);
        Check(!princess.InForce);
        princess.AdvanceTo(princess.Minute + 1);
        var post = Government(princess);
        Check(post.Incumbent && post.Terms == focus.Final && princess.Votes.All(v => v.Value.Version == post.Terms.Version));
        Check(princess.Central.Single().Version == post.Terms.Version && proposal.Approvals == 13);
    }

    private static void DraftResumes()
    {
        var focus = new ChancellorDraft();
        focus.AdvanceTo(focus.EndAt);
        Check(focus.Answer(Executive.Emperor, "clause-1", "nominate"));
        focus.AdvanceTo(focus.EndAt);
        Check(focus.Answer(Executive.Emperor, "clause-2", "executive"));
        focus.AdvanceTo(focus.EndAt);
        var saved = focus.Fork();
        Check(saved.Read() is { WorkDays: 40, Question: 3, Answered: 2, DailyCosts: .8m });
        Check(!saved.Answer(Executive.Emperor, "clause-1", "appoint") && !saved.Answer(Executive.Emperor, "clause-3", "elect"));
        saved.AdvanceTo(saved.EndAt);
        Check(saved.Read().Clauses.SequenceEqual(focus.Read().Clauses) && saved.Waiting!.InstanceId == "clause-3");
        Check(saved.Answer(Executive.Emperor, "clause-3", "report"));
        var after = saved.Fork();
        Check(!after.Answer(Executive.Emperor, "clause-3", "confirm") && after.Waiting == null);
        Check(after.Read() is { WorkDays: 40, Question: 0, Answered: 3, DailyCosts: .8m });
        after.AdvanceTo(after.EndAt);
        Check(after.Options.Single().Id == "leave" && after.Read() is { Question: 4, DailyCosts: 1.1m });
        Check(focus.Read().Question == 3 && saved.Answered == 3 && saved.Minute == focus.Minute);
        var noSupport = new ChancellorDraft(false);
        noSupport.AdvanceTo(noSupport.EndAt);
        Check(noSupport.Answer(Executive.Emperor, "clause-1", "appoint"));
        noSupport.AdvanceTo(noSupport.EndAt);
        Check(!noSupport.Options.Any(c => c.Id == "responsible"));
        Check(!noSupport.Answer(Executive.Emperor, "clause-2", "responsible"));
        Check(Page("votes").Progress == null && Page("draft old").Progress == null);
        Check(Page("draft start").Progress is { Question: 1, WorkDays: 10, DailyCosts: .2m });
        const string session = "draft start nominate advance executive advance confirm advance leave";
        Check(Page(session).Progress is { Question: 0, Answered: 4, Finished: false, ActiveSlots: 1 });
        Check(Page(session + " finish propose pass").Progress is { Finished: true, ActiveSlots: 0 });
        Invalid("draft start advance");
        Invalid("draft start nominate nominate");
        Invalid("draft start nominate finish");
        Invalid("draft start appoint advance responsible support");
        Invalid(session + " propose");
        Invalid(session + " finish finish");
    }
}
