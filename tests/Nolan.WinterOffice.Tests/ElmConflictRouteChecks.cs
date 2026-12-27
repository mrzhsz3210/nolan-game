using Nolan.Core.Winter;
using Nolan.Core.Winter.Office;

internal static partial class Program
{
    private static void ElmInheritedWithdrawal()
    {
        var hearing = WinterOffice.ElmConflict(new(false, Mandate: 2));
        var at = DecreeSession.At(new(1035, 11, 5)) + 18 * 60;
        const PreviousPower withdrawn = PreviousPower.Withdrawn;
        long midnight = WinterTransfer.Midnight;
        Check(hearing.LostPower && hearing.Minute == at + AdministrativeDesk.Day && hearing.SecondaryDays == 5);
        var old = WinterOffice.EveOfTransfer(withdrawn, midnight, at);
        Check(old.Minute == midnight && old.LostAt == at && old.Order == new WithdrawalOrder(at, at));
        Check(!old.SecondFocusEnabled && !old.Desk.Chair && old.LostBy == OfficeLoss.Withdrawal);
        Check(old.Desk.PoliticalPoints == 20 && old.Desk.AddedCrownPressure == 0);
        Check(old.Inspect(true) == WithdrawalBlock.Decided && !old.Sign(true, midnight));
        old.AdvanceTo(midnight + 21 * 60);
        Check(old.LostAt == at && old.BadEndingLocked && !old.Petition("register"));

        var fresh = WinterOffice.EveOfTransfer(withdrawn, midnight);
        Check(fresh.Order == new WithdrawalOrder(midnight - 1440, midnight - 180));
        fresh.AdvanceTo(midnight - 181);
        Check(fresh.LostAt == null && fresh.SecondFocusEnabled);
        fresh.AdvanceTo(midnight - 180);
        Check(fresh.LostAt == midnight - 180 && !fresh.SecondFocusEnabled);
        Throws<ArgumentException>(() => WinterOffice.EveOfTransfer(PreviousPower.Limited, midnight, at));
        Throws<ArgumentException>(() => WinterOffice.EveOfTransfer(withdrawn, midnight, midnight));
        Throws<ArgumentException>(() => WinterOffice.EveOfTransfer(withdrawn, midnight, -1));
    }

    private static void ElmWrittenPromises()
    {
        const string contact = LocalReplies + " bargain";
        var old = HouseTrial with { Promised = true };
        Check(Elm(contact, old).Choices.Any(c => c.Id == "honor"));
        Check(Elm(contact).Choices.Any(c => c.Id == "pledge"));
        Throws<ArgumentException>(() => Elm(contact + " pledge", old));
        Throws<ArgumentException>(() => Elm(contact + " honor"));
        var kept = Elm(contact + " honor finish", old);
        Check(kept is { Promised: true, CityDelivered: true, CityBroken: false, CityAction: "honor", CityCosts: 0 });
        Check(Elm(contact + " decline finish", old) is { CityBroken: true, CityDelivered: false });
        Check(!Elm(contact + " decline finish").CityBroken);
        var fresh = Elm(contact + " pledge");
        var paid = Elm(contact + " pledge deliver");
        var closed = Elm(contact + " pledge deliver finish");
        Check(fresh is { Promised: false, CityAction: "pledge", CityCosts: 2, CityDelivered: false });
        Check(fresh.CityDueAt == fresh.Minute + 7 * 1440 && fresh.Points == Elm(contact).Points - 2);
        Check(paid.CityDelivered && paid.Minute < paid.CityDueAt && !paid.CityBroken);
        Check(closed is { CityCosts: 2, Phase: 4, CityDelivered: true, CityBroken: false });
        var missed = Elm(contact + " pledge finish");
        Check(missed.CityBroken && !missed.CityDelivered && missed.CityCosts == 2);
        Check(missed.RailwayPaid == closed.RailwayPaid && missed.Points == closed.Points &&
            missed.CrisisCosts == closed.CrisisCosts);
        Throws<ArgumentException>(() => Elm(contact + " pledge pledge"));
        Throws<ArgumentException>(() => Elm(contact + " pledge deliver deliver"));
        Throws<ArgumentException>(() => Elm(contact + " pledge finish deliver"));
    }

    private static void ElmSettlement()
    {
        var early = Elm(ElmSettlementPath);
        Check(early.Phase == 1 && early.Stage == "authority" && early.Settled && early.Ruptured &&
            early.PowerStruggle && !early.Transferred && early.SpecialPermit && !early.Direct);
        Check(!early.CourtAccepted && early.CrisisCosts == .04m && early.CrisisSlots == 0 && early.ActiveSlots == 0);
        var normal = Elm(ElmSettlementPath + " report" + ElmPay);
        Check(normal.Partial && !normal.LostPower && normal.CanChair && normal.CanIssue);
        Check(normal.Frozen && normal.ActiveSlots == 0 && normal.CrisisSlots == 0 &&
            normal.PrimaryDays == early.PrimaryDays && normal.SecondaryDays == early.SecondaryDays);
        Check(normal.CrisisCosts == early.CrisisCosts && normal.OriginalCosts == early.OriginalCosts);
        Check(normal.RailwayDays > early.RailwayDays && normal.Cash != early.Cash);
        Check(normal.TakeoverAt < normal.WithdrawalAt && normal.WithdrawalAt < normal.TransferredAt);
        Check(!Elm(ElmSettlementPath + " retain").Partial);
        const string middle = PetitionCourt + " judicial recuse finish";
        Check(Elm(middle) is { Phase: 2, CourtAccepted: true, Settled: true, RulingAt: null });
        var receipt = Elm(middle + " report" + ElmPay);
        Check(receipt.TakeoverAt == early.TakeoverAt && receipt.RulingAt > receipt.TransferredAt &&
            receipt.FindingsAt > receipt.RulingAt && receipt.PublicFindings);
        Check(Elm(PetitionCourt + " judicial keep finish").Phase == 3);
        Check(Elm(ElmArrival + " accord guard finish").Phase == 2);
    }

    private static void ElmStandOff()
    {
        var before = Elm(LastMinute);
        Check(before is { Phase: 4, Stage: "final", FamilyConsent: true, Settled: false, Frozen: true });
        Check(before.WithdrawalAt == null && before.CrisisDays == 60 && before.ActiveSlots == 1);
        Check(before.Choices.Select(x => x.Id).SequenceEqual(["remove", "joint"]));
        foreach (string step in new[] { "remove", "joint" })
        {
            var after = Elm(LastMinute + " " + step + " report" + ElmPay);
            Check(after.Closed && after.Settled && after.PowerStruggle && after.Ruptured &&
                after.WithdrawalAt == before.Minute + 30 && after.CrisisCosts == 1.20m);
            Check(after.Minute < DecreeSession.At(new(1036, 12, 12)));
        }
        var noConsent = Elm(ElmEmergency + " withdraw private finish");
        Check(!noConsent.FamilyConsent && noConsent.Settled && noConsent.Stage == "authority");
        Throws<ArgumentException>(() => Elm(LastMinute + " fire"));
        Throws<ArgumentException>(() => Elm(LastMinute + " accede"));
        var lost = HouseTrial with { Mandate = 2 };
        Throws<ArgumentException>(() => Elm(LocalReplies + " bargain", lost));
        Check(Elm(ElmArrival + " local contest guard finish reserve keep finish bargain", lost).Phase == 3);
        Check(Elm(LastMinute + " remove preserve" + ElmPay, lost) is { LostPower: true, CanChair: false, Paid: 2000 });
    }

    private static void ElmLegalReplay()
    {
        Throws<ArgumentOutOfRangeException>(() => Elm("", new(true, Mandate: -1)));
        Throws<ArgumentOutOfRangeException>(() => Elm("", new(false, Mandate: 3)));
        Throws<ArgumentException>(() => Elm("seal").RequiredRole("direct"));
        Throws<ArgumentException>(() => Elm("seal sign first second direct"));
        Check(Elm("seal sign").RequiredRole("first") == "Either");
        foreach (bool court in new[] { false, true })
        foreach (bool reverse in new[] { false, true })
        foreach (bool old in new[] { false, true })
        foreach (int office in new[] { 0, 1, 2 })
        {
            var input = new ElmConflictInput(court, reverse, old, office, true);
            var steps = new List<string>();
            while (true)
            {
                var result = WinterOffice.ElmConflict(input, [.. steps]);
                Check(result.History.Length == steps.Count && steps.Count <= 40);
                Check(result.Closed == (result.Choices.Length == 0));
                if (result.Closed)
                {
                    Check(result.NextMinute == null && result.Paid == 2000);
                    break;
                }
                Check(result.NextMinute >= result.Minute);
                Check(result.Choices.Length is >= 1 and <= 4);
                foreach (var choice in result.Choices)
                    Check(result.RequiredRole(choice.Id) is "Oswin" or "Ilena" or "Either");
                var again = WinterOffice.ElmConflict(input, [.. steps]);
                Check(result.Minute == again.Minute && again.History.SequenceEqual(result.History) &&
                    again.Accounts.SequenceEqual(result.Accounts) && result.Choices.SequenceEqual(again.Choices) &&
                    result.Documents.SequenceEqual(again.Documents) && result.Slots.SequenceEqual(again.Slots));
                steps.Add(result.Stage == "reply" ? "seal" : result.Choices[0].Id);
            }
        }
    }
}
