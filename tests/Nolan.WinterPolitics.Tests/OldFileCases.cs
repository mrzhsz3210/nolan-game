using Nolan.Core.Winter.Politics;
using static Nolan.Core.Winter.Politics.OldFact;
using static Nolan.Core.Winter.Politics.OldReader;
using static Nolan.Core.Winter.Politics.OldSource;
using static Nolan.Core.Winter.Politics.WinterCabinet;

internal static partial class Program
{
    private static void OldFileStories()
    {
        var first = OldFile("", 0);
        Check(first.SeenCount == 1 && first.Seen(ReadAt2040) && first.Seen(PeopleInside));
        Check(first.Seen(EvacuationUnconfirmed) && first.Seen(ForwardedWithNote) && first.Seen(CouldWarn));
        Check(first.Seen(WaitedForReply) && first.Seen(WantedToCoordinateRescue) && first.Seen(NoChairMandate));
        Check(!first.Seen(VogtChoseToWait) && first.For(Vogt).IsEmpty && first.For(Oswin).IsEmpty);

        var second = OldFile("", 1);
        Check(second.Seen(CouldInterrupt) && second.Seen(VogtChoseToWait) && second.Seen(PresentedAt2215));
        Check(!second.Seen(AssumedFollowUp) && !second.Seen(IssuedAt2230));
        var third = OldFile("", 2);
        Check(third.Seen(AssumedFollowUp) && third.Seen(IssuedAt2230) && third.Seen(SignedAndSealed));
        Check(third.Seen(OrderedRapidSuppression) && third.Seen(NoEvacuationClause));
        Check(!third.Seen(GuardUsedForbiddenSpell) && third.For(Family).IsEmpty);
        var fourth = OldFile("", 3);
        Check(fourth.StoryComplete && fourth.Seen(GuardUsedForbiddenSpell) && fourth.Seen(FactoryDestroyed));
        Check(fourth.Seen(BeamBeforeExtinguishing) && fourth.Seen(DeathTimeUnknown));
        Check(fourth.Seen(InformedOfSpellBeforeRelief) && fourth.Seen(UsedBulletinForRelief));

        foreach (string answer in new[] { "seal", "extract", "publish" })
        {
            var sent = OldFile(answer, 5);
            Check(sent.StoryComplete && sent.SeenCount == 4);
            Check(Enum.GetValues<OldFact>().All(f => sent.Seen(f) == fourth.Seen(f)));
            Check(!sent.Seen(OrderedVogtToWait) && !sent.Seen(EvacuationConfirmed));
            Check(!sent.Seen(ExplicitDeathOrder) && !sent.Seen(ExactDeathTime));
        }
    }

    private static void OldFileWitnesses()
    {
        var v = OldFile("publish", 5);
        foreach (var reader in new[] { Ilena, Vogt, Oswin })
        {
            Check(v.For(reader).Any(t => t.Source == Telegram && t.Facts.Contains(EvacuationUnconfirmed)));
            Check(v.For(reader).Any(t => t.Source == Note && t.Facts.Contains(FollowUpPromised)));
            Check(!v.Knows(reader, EvacuationConfirmed) && !v.Knows(reader, OrderedVogtToWait));
            Check(!v.CanCite(reader, Telegram) && !v.CanCite(reader, Note));
        }
        Check(v.Knows(Vogt, VogtChoseToWait) && !v.Knows(Oswin, VogtChoseToWait));
        Check(v.Knows(Ilena, WantedToCoordinateRescue) && !v.Knows(Oswin, WantedToCoordinateRescue));
        Check(v.Knows(Oswin, AssumedFollowUp) && !v.Knows(Ilena, AssumedFollowUp));
        Check(v.For(Oswin).Any(t => t.Source == OriginalOrder && t.Facts.Contains(NoEvacuationClause)));
        Check(v.For(Ilena).Any(t => t.Source == AfterActionNotice && t.Facts.Contains(InformedOfSpellBeforeRelief)));
        Check(!v.For(Ilena).Any(t => t.Source == Personal && t.Facts.Contains(GuardUsedForbiddenSpell)));
        Check(v.For(Matthias).Any(t => t.Source == Personal && t.Facts.Contains(BeamBeforeExtinguishing)));
        Check(!v.Knows(Matthias, GuardUsedForbiddenSpell) && !v.Knows(Matthias, ExactDeathTime));
        Check(!v.CanCite(Matthias, BeamBeforeExtinguishing));
    }

    private static void OldFileDelivery()
    {
        foreach (string answer in new[] { "seal", "extract", "publish" })
        {
            var chosen = OldFile(answer, 4);
            Check(!chosen.Pending && !chosen.Delivered && chosen.Disclosure == answer);
            var sent = OldFile(answer, 5);
            Check(sent.Delivered && !sent.Pending && sent.Disclosure == answer);
            Check(sent.FamilyCanCiteOrder == (answer == "publish") && sent.PublicCanCiteOrder == sent.FamilyCanCiteOrder);
            Check(sent.FamilyCanCiteExtract == (answer == "extract") && !sent.PublicCanCiteExtract);
            foreach (var recipient in new[] { Family, Public })
            {
                Check(!chosen.CanCite(recipient, SealedReply) && !chosen.CanCite(recipient, RegisterExtract));
                Check(!chosen.CanCite(recipient, PublishedOrder) && !chosen.Knows(recipient, OrderedRapidSuppression));
                Check(sent.CanCite(recipient, BulletinCitesFightingAndFire));
                Check(sent.CanCite(recipient, AccessRestricted) == (answer == "seal" && recipient == Family));
                Check(sent.CanCite(recipient, IssuedAt2230) == (answer == "extract" && recipient == Family));
                Check(sent.CanCite(recipient, SignedAndSealed) == (answer == "publish"));
                Check(sent.CanCite(recipient, OrderedRapidSuppression) == (answer == "publish"));
                Check(sent.CanCite(recipient, NoEvacuationClause) == (answer == "publish"));
                foreach (var fact in new[] { GuardUsedForbiddenSpell, BeamBeforeExtinguishing, AssumedFollowUp,
                    WantedToCoordinateRescue, InformedOfSpellBeforeRelief, ExplicitDeathOrder, ExactDeathTime })
                    Check(!sent.Knows(recipient, fact) && !sent.CanCite(recipient, fact));
            }
            Check(sent.PublicHeardRumor && !sent.Knows(Public, DoubtsAboutBulletin) && !sent.CanCite(Public, Rumor));
            Check(!sent.CanProveDeathTime && !chosen.FamilyCanCiteOrder && !chosen.FamilyCanCiteExtract);
        }
    }

    private static void OldFileBoundaries()
    {
        Throws<ArgumentOutOfRangeException>(() => OldFile("", -1));
        Throws<ArgumentOutOfRangeException>(() => OldFile("publish", 6));
        Throws<ArgumentException>(() => OldFile("", 5));
        Throws<ArgumentException>(() => OldFile("rewrite", 2));
        Throws<ArgumentException>(() => OldFile(null!, 4));
        for (int phase = 0; phase <= 4; phase++)
        {
            var v = OldFile("", phase);
            Check(!v.Delivered && v.Pending == (phase == 4) && v.PublicHeardRumor == (phase == 4));
            Check(v.SeenCount == Math.Min(phase + 1, 4) && v.StoryComplete == (phase >= 3));
            foreach (string answer in new[] { "seal", "extract", "publish" })
            {
                var replay = OldFile(answer, phase);
                Check(replay.Disclosure == (phase < 4 ? "" : answer));
                foreach (var reader in Enum.GetValues<OldReader>())
                {
                    Check(replay.For(reader).All(t => t.Phase <= phase && t.Reader == reader));
                    Check(Enum.GetValues<OldFact>().All(f => v.Knows(reader, f) == replay.Knows(reader, f)
                        && v.CanCite(reader, f) == replay.CanCite(reader, f)));
                }
            }
        }
    }
}
