using System.Collections.Immutable;
using static Nolan.Core.Winter.Politics.OldFact;
using static Nolan.Core.Winter.Politics.OldReader;
using static Nolan.Core.Winter.Politics.OldSource;

namespace Nolan.Core.Winter.Politics;

public enum OldReader { Ilena, Vogt, Oswin, Matthias, Family, Public }

public enum OldSource
{
    Personal, Telegram, Note, OriginalOrder, AfterActionNotice, Bulletin, Rumor,
    SealedReply, RegisterExtract, PublishedOrder
}

/// <summary>可核对的命题。列在这里不表示命题为真，须按场次或实际来源查询。</summary>
public enum OldFact
{
    ReadAt2040, PeopleInside, EvacuationUnconfirmed, ForwardedWithNote, FollowUpPromised,
    CouldWarn, WaitedForReply, WantedToCoordinateRescue, NoChairMandate,
    CouldInterrupt, VogtChoseToWait, PresentedAt2215, AssumedFollowUp,
    IssuedAt2230, SignedAndSealed, OrderedRapidSuppression, NoEvacuationClause,
    BeamBeforeExtinguishing, GuardUsedForbiddenSpell, FactoryDestroyed,
    InformedOfSpellBeforeRelief, UsedBulletinForRelief, BulletinCitesFightingAndFire,
    DoubtsAboutBulletin, AccessRestricted, DeathTimeUnknown,
    ExactDeathTime, EvacuationConfirmed, ExplicitDeathOrder, OrderedVogtToWait
}

/// <summary>读过一份内部材料，或自己经历过一件事，均不自动产生可对外援引的文书。</summary>
public sealed record OldTrace(int Phase, OldReader Reader, OldSource Source, ImmutableArray<OldFact> Facts)
{
    public bool Citable => Source is Bulletin or SealedReply or RegisterExtract or PublishedOrder;
}

/// <summary>场次按玩家看到的次序累计。人物只从自己的经历、材料和收到的答复中取证。</summary>
public sealed record OldFileView
{
    private readonly ImmutableArray<OldTrace> _records;
    private readonly ImmutableArray<ImmutableArray<OldFact>> _scenes;

    internal OldFileView(int phase, string disclosure, ImmutableArray<ImmutableArray<OldFact>> scenes,
        ImmutableArray<OldTrace> records)
        => (Phase, Disclosure, _scenes, _records) = (phase, disclosure, scenes, records);

    public int Phase { get; }
    public string Disclosure { get; }
    public bool Pending => Phase == 4 && Disclosure == "";
    public bool Delivered => Phase == 5;
    public int SeenCount => _scenes.Length;
    public bool StoryComplete => SeenCount == 4;
    public bool Seen(OldFact fact) => _scenes.Any(scene => scene.Contains(fact));

    public ImmutableArray<OldTrace> For(OldReader reader) =>
        [.. _records.Where(t => t.Reader == reader)];

    public bool Knows(OldReader reader, OldFact fact) =>
        _records.Any(t => t.Reader == reader && t.Source != Rumor && t.Facts.Contains(fact));

    public bool CanCite(OldReader reader, OldFact fact) =>
        _records.Any(t => t.Reader == reader && t.Citable && t.Facts.Contains(fact));

    public bool CanCite(OldReader reader, OldSource source) =>
        _records.Any(t => t.Reader == reader && t.Citable && t.Source == source);

    public bool FamilyCanCiteOrder => CanCite(Family, PublishedOrder);
    public bool FamilyCanCiteExtract => CanCite(Family, RegisterExtract);
    public bool PublicCanCiteOrder => CanCite(Public, PublishedOrder);
    public bool PublicCanCiteExtract => CanCite(Public, RegisterExtract);
    public bool PublicHeardRumor => _records.Any(t => t.Reader == Public && t.Source == Rumor);
    public bool CanProveDeathTime => _records.Any(t => t.Citable && t.Facts.Contains(ExactDeathTime));
}

public static partial class WinterCabinet
{
    // 只给玩家呈现的内容。厂门目击者不因此知道施术经过，兄妹也不能互读心事。
    private static readonly ImmutableArray<ImmutableArray<OldFact>> OldScenes =
    [
        [ReadAt2040, PeopleInside, EvacuationUnconfirmed, ForwardedWithNote, FollowUpPromised,
            CouldWarn, WaitedForReply, WantedToCoordinateRescue, NoChairMandate],
        [CouldInterrupt, VogtChoseToWait, PresentedAt2215],
        [EvacuationUnconfirmed, AssumedFollowUp, IssuedAt2230, SignedAndSealed,
            OrderedRapidSuppression, NoEvacuationClause],
        [BeamBeforeExtinguishing, GuardUsedForbiddenSpell, FactoryDestroyed, DeathTimeUnknown,
            InformedOfSpellBeforeRelief, BulletinCitesFightingAndFire, UsedBulletinForRelief]
    ];

    /// <summary>0 至 3 为四场往事，4 为现时请求和答复选择，5 为实际送达。具体公开范围仅供冬赈试演。</summary>
    public static OldFileView OldFile(string disclosure, int phase)
    {
        if (phase is < 0 or > 5)
            throw new ArgumentOutOfRangeException(nameof(phase));
        if (disclosure is not ("" or "seal" or "extract" or "publish") || phase == 5 && disclosure == "")
            throw new ArgumentException("送达须有已选定的答复。", nameof(disclosure));

        var records = ImmutableArray.CreateBuilder<OldTrace>();
        void Record(int at, OldReader reader, OldSource source, params ImmutableArray<OldFact> facts)
        {
            if (at <= phase)
                records.Add(new(at, reader, source, facts));
        }

        Record(0, Ilena, Telegram, PeopleInside, EvacuationUnconfirmed);
        Record(0, Ilena, Personal, ReadAt2040, ForwardedWithNote, CouldWarn, WaitedForReply,
            WantedToCoordinateRescue, NoChairMandate);
        Record(0, Ilena, Note, FollowUpPromised);

        Record(1, Vogt, Telegram, PeopleInside, EvacuationUnconfirmed);
        Record(1, Vogt, Note, FollowUpPromised);
        Record(1, Vogt, Personal, CouldInterrupt, VogtChoseToWait, PresentedAt2215);

        Record(2, Oswin, Telegram, PeopleInside, EvacuationUnconfirmed);
        Record(2, Oswin, Note, FollowUpPromised);
        Record(2, Oswin, Personal, AssumedFollowUp, IssuedAt2230, SignedAndSealed);
        Record(2, Oswin, OriginalOrder, OrderedRapidSuppression, NoEvacuationClause);

        Record(3, Matthias, Personal, BeamBeforeExtinguishing);
        Record(3, Ilena, AfterActionNotice, InformedOfSpellBeforeRelief, FactoryDestroyed);
        Record(3, Ilena, Personal, UsedBulletinForRelief);
        Record(3, Ilena, Bulletin, BulletinCitesFightingAndFire);
        Record(3, Family, Bulletin, BulletinCitesFightingAndFire);
        Record(3, Public, Bulletin, BulletinCitesFightingAndFire);
        Record(4, Public, Rumor, DoubtsAboutBulletin);

        // 选择答复不等于送达。原令、发令登记、行动回报三者各自独立。
        switch (disclosure)
        {
            case "seal":
                Record(5, Family, SealedReply, AccessRestricted);
                break;
            case "extract":
                Record(5, Family, RegisterExtract, IssuedAt2230);
                break;
            case "publish":
                Record(5, Family, PublishedOrder, SignedAndSealed, OrderedRapidSuppression, NoEvacuationClause);
                Record(5, Public, PublishedOrder, SignedAndSealed, OrderedRapidSuppression, NoEvacuationClause);
                break;
        }
        return new(phase, phase < 4 ? "" : disclosure, OldScenes[..Math.Min(phase + 1, OldScenes.Length)],
            records.ToImmutable());
    }
}
