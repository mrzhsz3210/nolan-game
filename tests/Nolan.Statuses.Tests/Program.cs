using System.Runtime.CompilerServices;

internal static partial class Program
{
    private static int Main()
    {
        Action[] tests =
        [
            OrdinaryRatesAddBeforeLimits,
            FlatAndStagedFactors,
            ExplainContributionsInStableOrder,
            RejectInvalidModifiersAndOverflow,
            SeparateBillsFallBackAndExpire,
            RefreshUpdatesOnlyThisSource,
            SuppressionDoesNotStopTime,
            RepeatedAndOverlappingSuppression,
            StageJumpAndIndependentBranches,
            PermanentFlagsPrehistoryAndPublicSources,
            AdditiveAndConfiguredMerge,
            ReplaceAllOldSourcesWithoutResurrection,
            PriorityAndSimultaneousConflicts,
            MutualConflictsAndSuppressionChain,
            ExplicitStageChangeCancelsOldPlan,
            WeightedFactorsAndPrivateFlags,
            ManySourcesMatchMinuteReplayAcrossRestores,
            InvalidDefinitionsGrantsAndFailedBatchAreAtomic
        ];

        int failed = 0;
        foreach (var test in tests)
        {
            try
            {
                test();
                Console.WriteLine($"PASS {test.Method.Name}");
            }
            catch (Exception error)
            {
                failed++;
                Console.Error.WriteLine($"FAIL {test.Method.Name} {error}");
            }
        }

        Console.WriteLine($"Statuses tests passed {tests.Length - failed}/{tests.Length}");
        return failed == 0 ? 0 : 1;
    }

    private static void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string? expression = null)
    {
        if (!condition)
            throw new InvalidOperationException(expression);
    }

    private static void Reject<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name}");
    }
}
