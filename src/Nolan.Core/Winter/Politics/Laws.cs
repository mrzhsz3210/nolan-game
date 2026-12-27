using System.Collections.Immutable;

namespace Nolan.Core.Winter.Politics;

public enum LegalSource { Assembly, DirectPolicy }
public enum ReformPath { OpenProcedure, DirectChange }

/// <summary>一个条款只记录本次变更的部分，分期实施时可各有生效日。</summary>
public sealed record Provision(string Topic, string? Value, DateOnly Effective);
public sealed record Enactment(string Subject, string Version, DateOnly Signed, LegalSource Source, string SourceId,
    ImmutableArray<Provision> Provisions);
public sealed record CourtQuestion(string Id, string Subject, DateOnly Filed, string Description);

/// <summary>
/// 一份历史按实际通过的途径追加颁行记录。签署版本可见，条款在生效前仍查上一版。
/// 法院争议只登记所涉事项，变更权限必须另有正式决定。
/// </summary>
public sealed record LawBook
{
    private ImmutableHashSet<string> Repealable { get; }
    public ImmutableArray<Enactment> History { get; private init; } = [];
    public ImmutableArray<CourtQuestion> Hearings { get; private init; } = [];

    public LawBook(IEnumerable<string> repealable) => Repealable = repealable.ToImmutableHashSet(StringComparer.Ordinal);

    public LawBook Publish(string subject, Act vote, ImmutableArray<Provision> provisions)
    {
        if (vote.Stage != ActStage.Enacted || vote.Signed is not DateOnly date || vote.Effective is not DateOnly effective)
            throw new InvalidOperationException("No promulgated act available.");
        return Append(new(subject, vote.TextVersion, date, LegalSource.Assembly, vote.Id, provisions), effective);
    }

    public LawBook Publish(string subject, string version, PolicyProgram policies, string focusId,
        DateOnly epoch, ReformPath route, ImmutableArray<Provision> provisions)
    {
        if (route != ReformPath.DirectChange || !policies.Completed.TryGetValue(focusId, out long minute))
            throw new InvalidOperationException("The focus does not directly establish this rule.");
        var date = epoch.AddDays(checked((int)(minute / PolicyProgram.Day)));
        return Append(new(subject, version, date, LegalSource.DirectPolicy, focusId, provisions), date);
    }

    private LawBook Append(Enactment edition, DateOnly earliest)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(edition.Subject);
        ArgumentException.ThrowIfNullOrWhiteSpace(edition.Version);
        if (edition.Provisions.IsDefaultOrEmpty ||
            edition.Provisions.Select(p => p.Topic).Distinct().Count() != edition.Provisions.Length ||
            !History.IsEmpty && edition.Signed < History[^1].Signed ||
            History.Any(e => e.Subject == edition.Subject && e.Version == edition.Version))
            throw new InvalidOperationException("Duplicate, out-of-order or incomplete enactment.");
        foreach (var clause in edition.Provisions)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(clause.Topic);
            if (clause.Effective < earliest ||
                clause.Value == null && (!Repealable.Contains(edition.Subject) ||
                    Applicable(edition.Subject, clause.Topic, edition.Signed) == null))
                throw new InvalidOperationException("Premature or unauthorized provision.");
            if (clause.Value != null)
                ArgumentException.ThrowIfNullOrWhiteSpace(clause.Value);
        }
        return this with { History = History.Add(edition) };
    }

    public Enactment? Promulgated(string subject, DateOnly date) =>
        History.LastOrDefault(e => e.Subject == subject && e.Signed <= date);

    public string? Applicable(string subject, string topic, DateOnly date) =>
        History.Where(e => e.Subject == subject && e.Signed <= date).SelectMany(e => e.Provisions)
            .LastOrDefault(p => p.Topic == topic && p.Effective <= date)?.Value;

    public LawBook Refer(CourtQuestion question)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(question.Id);
        ArgumentException.ThrowIfNullOrWhiteSpace(question.Description);
        if (Hearings.Any(h => h.Id == question.Id) || Promulgated(question.Subject, question.Filed) == null)
            throw new InvalidOperationException("Duplicate inquiry or no such law.");
        return this with { Hearings = Hearings.Add(question) };
    }
}
