using System.Collections.Immutable;
using Nolan.Core.Narrative;

namespace Nolan.Core.Winter.Office;

public enum PaperRoute { Official, NamedWitness, Sealed, Press, Personal, RegistrationOnly }

/// <summary>文件的形成、送抵及准许查阅是独立条件。公开报道可以引出复查，不能充当未收到的原件。</summary>
public sealed record OfficePaper(string Id, string Title, string Recipient, long CreatedAt, long DeliveredAt,
    RecordSource Proves, PaperRoute Route = PaperRoute.Official, bool PoliticalInstruction = false,
    bool Military = false);

public sealed class OfficeDossier
{
    private readonly ImmutableDictionary<string, OfficePaper> _papers;
    private NarrativeSession _narrative;
    private ImmutableDictionary<string, long> _receipts = ImmutableDictionary<string, long>.Empty;
    private ImmutableHashSet<string> _returned = [];

    public OfficeDossier(string reader, IEnumerable<OfficePaper> papers)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reader);
        Reader = reader;
        _papers = papers.ToImmutableDictionary(p => p.Id, StringComparer.Ordinal);
        foreach (var p in _papers.Values)
            if (string.IsNullOrWhiteSpace(p.Id) || string.IsNullOrWhiteSpace(p.Title) ||
                !Enum.IsDefined(p.Route) || string.IsNullOrWhiteSpace(p.Recipient) ||
                p.CreatedAt < 0 || p.DeliveredAt < p.CreatedAt ||
                p.PoliticalInstruction && p.Route is not (PaperRoute.Official or PaperRoute.Sealed))
                throw new ArgumentException("Invalid office material.", nameof(papers));
        _narrative = new("winter", reader, new Dictionary<string, int>(), [],
            _papers.Values.Select(x => new NarrativeMaterial(x.Id, x.Title, string.Empty)));
    }

    public RecordSource Evidence { get; private set; }
    public string Reader { get; }

    public OfficeDossier Fork()
    {
        var copy = (OfficeDossier)MemberwiseClone();
        copy._narrative = NarrativeSession.Restore(_narrative.Capture());
        return copy;
    }

    public bool Receive(string id, long minute, IrenaMandate mandate, bool authorizedPurpose = false,
        bool unsealed = false)
    {
        if (!_papers.TryGetValue(id, out var paper) || minute < paper.DeliveredAt ||
            Reader != "irena" && paper.Route is PaperRoute.Official or PaperRoute.Sealed) return false;
        bool permitted = paper.Route switch
        {
            PaperRoute.Official => mandate.CanRead(paper.Military),
            PaperRoute.NamedWitness or PaperRoute.RegistrationOnly => authorizedPurpose,
            PaperRoute.Sealed => unsealed && mandate.CanRead(paper.Military),
            PaperRoute.Press or PaperRoute.Personal => true,
            _ => false
        };
        return permitted && Register(paper, minute);
    }

    public bool AtCourt(string id, long minute, bool submitted)
    {
        if (Reader != "oswin" || !submitted || !_papers.TryGetValue(id, out var paper) ||
            minute < paper.DeliveredAt || paper.Route != PaperRoute.Official) return false;
        return Register(paper, minute);
    }

    private bool Register(OfficePaper paper, long minute)
    {
        string id = paper.Id;
        bool learned = paper.Route == PaperRoute.Press ? _narrative.Publish(id) :
            _narrative.Receive(paper.Recipient, id);
        if (!learned) return false;
        _receipts = _receipts.Add(id, minute);
        if (paper.Route is not (PaperRoute.Press or PaperRoute.RegistrationOnly)) Evidence |= paper.Proves;
        return true;
    }

    public long? Receipt(string id) => _receipts.TryGetValue(id, out var time) ? time : null;
    public bool HasOriginal(string id) => _receipts.ContainsKey(id) && !_returned.Contains(id) &&
        _papers[id].Route is PaperRoute.Official or PaperRoute.Sealed;
    public bool CanUseOriginal(string id, IrenaMandate mandate) =>
        HasOriginal(id) && mandate.CanRead(_papers[id].Military);
    public bool ReturnOriginal(string id)
    {
        if (!HasOriginal(id)) return false;
        _returned = _returned.Add(id);
        return true;
    }

    public bool MayCitePolitically(string id) => HasOriginal(id) && _papers[id].PoliticalInstruction;
    public ImmutableArray<string> Attachments(IrenaMandate mandate, long minute) => _receipts
        .Where(e => e.Value <= minute && _papers[e.Key].Route == PaperRoute.Official && CanUseOriginal(e.Key, mandate))
        .OrderBy(e => e.Value).ThenBy(e => e.Key, StringComparer.Ordinal)
        .Select(e => _papers[e.Key].Title).ToImmutableArray();

    public ImmutableArray<string> Titles => _narrative.Query().Materials.Values
        .OrderBy(x => _receipts[x.Id]).ThenBy(x => x.Id, StringComparer.Ordinal)
        .Select(x => x.Title).ToImmutableArray();
}
