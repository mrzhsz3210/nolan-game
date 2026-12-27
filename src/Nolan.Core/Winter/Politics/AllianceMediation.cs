using System.Collections.Immutable;

namespace Nolan.Core.Winter.Politics;

/// <summary>剧情规定分裂原因和倾向。MediationPrice 为空表示此次分裂不可干预。</summary>
public sealed record PartyDispute(string Id, string Party, string Successor, ImmutableArray<string> Convictions,
    decimal? MediationPrice, string? RequiredPolicy = null);

public enum MediationBlock { None, ScriptedSplit, MissingPolicy, InsufficientPoints }
public sealed record MediationOffer(int Departing, decimal? Price, MediationBlock Block)
{
    public bool Available => Block == MediationBlock.None;
}
public sealed record DisputeDecision(DateOnly On, string Party, string Successor, int Departing, bool Mediated,
    decimal Paid);

public sealed partial record RoyalPolitics
{
    public ImmutableDictionary<string, DisputeDecision> Disputes { get; private init; } =
        ImmutableDictionary<string, DisputeDecision>.Empty;

    public MediationOffer PreviewMediation(PartyDispute dispute) => ConsiderDispute(dispute).Offer;

    /// <summary>先核对仍在任的分裂派、盟籍及本案权限。预览生成的候选名册不会改变议席或动用点数。</summary>
    private (MediationOffer Offer, Chamber Separated) ConsiderDispute(PartyDispute dispute)
    {
        RequireGovernance();
        ArgumentNullException.ThrowIfNull(dispute);
        ArgumentException.ThrowIfNullOrWhiteSpace(dispute.Id);
        if (dispute.MediationPrice <= 0 || dispute.Convictions.IsDefaultOrEmpty ||
            dispute.Convictions.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Invalid price or cause of a party split.", nameof(dispute));
        var house = Parliament.House;
        if (Disputes.ContainsKey(dispute.Id) || !house.Parties.TryGetValue(dispute.Party, out var party) ||
            party.Alliance == null || !house.Parties.ContainsKey(dispute.Successor))
            throw new InvalidOperationException("No open dispute for this alliance member.");
        var separated = house.Split(dispute.Party, dispute.Successor, dispute.Convictions);
        var reason = dispute.MediationPrice == null ? MediationBlock.ScriptedSplit :
            dispute.RequiredPolicy is { } policy && !Program.Completed.ContainsKey(policy) ? MediationBlock.MissingPolicy :
            Program.Points < dispute.MediationPrice ? MediationBlock.InsufficientPoints : MediationBlock.None;
        return (new(separated.CountParty(dispute.Successor), dispute.MediationPrice, reason), separated);
    }

    public RoyalPolitics SettleDispute(PartyDispute dispute, bool mediate)
    {
        var (offer, separated) = ConsiderDispute(dispute);
        if (mediate && !offer.Available)
            throw new InvalidOperationException("This dispute cannot be mediated here.");
        decimal paid = mediate ? offer.Price!.Value : 0m;
        var outcome = new DisputeDecision(Parliament.Today, dispute.Party, dispute.Successor,
            offer.Departing, mediate, paid);
        return this with
        {
            Program = mediate ? Program.Spend(paid) : Program,
            Parliament = mediate ? Parliament : Parliament.WithChamber(separated),
            Disputes = Disputes.Add(dispute.Id, outcome)
        };
    }
}
