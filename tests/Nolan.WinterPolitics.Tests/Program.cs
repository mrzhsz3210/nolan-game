using System.Runtime.CompilerServices;
using Nolan.Core.Winter.Politics;

internal static partial class Program
{
    private static int Main()
    {
        Action[] cases =
        [
            FirstDecree, BankFirst, InterruptedWork, Emergency, DailyCosts, ExitAndRestore, PolicyGates,
            Calendar, CabinetDates, AgendaPressure, VoteMatrix, OverNewYear, CabinetEnumeration,
            Quorum, RollCall, Negotiations, Acts, Amendments, Consent, VetoCosts, Priority, ReturnOverlap,
            SplitsAndMergers, Alliances, AllianceMediation, NominationRounds, IndependentOrParty, LostLastSeat,
            ElectionDateAndCensus, StrictMajorityGrid, FoundingChoices, FoundingTie, FoundingAdvice, RetentionAndVacancies,
            Prohibitions, ForcedClosure, PowerTransfer, Comparisons, PublicCurrents, MunicipalCampaign,
            FullElection, SilentChange, Promises, PolicyEvents, HorizonBounds, PoliticalRatesAndPrestige,
            InterimMeetings, NewTalkAfterDefeat, Enactments, PolicyChange, ClosedSecondSlot,
            TrialAttendance, TrialMotions, TrialGrid, Drafting, DelayedGuarantee, ContinuousStanding,
            ProlongedStress, OpeningGuarantee, SeparateSittings, ReviewChoices, ReturnEscalation,
            TaxDocuments, TaxPairing, OctoberAgenda, TaxOutcomeGrid, TaxEditions, TaxRevisionBoundaries,
            WorkshopNormal, WorkshopVotes, WorkshopMonopoly, WorkshopProhibition, WorkshopTree, WorkshopIsolation,
            AtlasBoundaries, PressSchedule, TwoCityDebate, AtlasKnowledge, AtlasElection,
            SupportCensus, SupportResults, SupportTiming, SupportIsolation,
            CabinetMinutes, TalkCharges, PublicPledge, PublicBallots, FranchiseSchedule,
            OldFileStories, OldFileWitnesses, OldFileDelivery, OldFileBoundaries,
            HearingAgenda, HearingMandates, HearingSignatures, HearingVoting, HearingQuorum, HearingVisibility,
            ContestOpening, ContestTalks, ContestAccord, ContestAuthority,
            ContestCounting, ContestResources, ContestPressure, ContestEvents, ContestReplay
        ];
        int passed = 0;
        foreach (var test in cases)
        {
            try
            {
                test();
                Console.WriteLine($"PASS {test.Method.Name}");
                passed++;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine($"FAIL {test.Method.Name} {error}");
            }
        }
        Console.WriteLine($"WinterPolitics tests passed {passed}/{cases.Length}");
        return passed == cases.Length ? 0 : 1;
    }

    private static void Check(bool ok, [CallerArgumentExpression(nameof(ok))] string? expression = null)
    {
        if (!ok)
            throw new InvalidOperationException(expression);
    }

    private static void Throws<T>(Action operation) where T : Exception
    {
        try { operation(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name}");
    }
}
