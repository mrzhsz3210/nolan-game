using System.Collections.Immutable;

namespace Nolan.Core.Winter.Politics;

public enum PromiseTarget { File, Convene, Approve, Enact, IssueReview, DeliverRelief }
public enum PromiseStatus { Pending, Kept, Broken }

public sealed record PromiseTerms(string Id, string Recipient, string Text, string Case, PromiseTarget Target,
    DateOnly Deadline, string Consequences, int WarnDays);
public sealed record PromiseRecord(PromiseTerms Terms, DateOnly Accepted, PromiseStatus Status = PromiseStatus.Pending,
    DateOnly? Decided = null);

/// <summary>
/// 政治承诺按原话的履约标准单独核实。议案被否、换届及受理人变更均不会移除承诺。
/// 试算在截止日当日先接受完成记录，再由日结判定失约。前一日存档保留待办。
/// </summary>
public sealed record PoliticalPromises
{
    public ImmutableDictionary<string, PromiseRecord> Items { get; private init; } =
        ImmutableDictionary<string, PromiseRecord>.Empty;
    public DateOnly? ClosedThrough { get; private init; }

    public PoliticalPromises Accept(PromiseTerms terms, DateOnly date)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(terms.Id);
        ArgumentException.ThrowIfNullOrWhiteSpace(terms.Case);
        ArgumentException.ThrowIfNullOrWhiteSpace(terms.Recipient);
        ArgumentException.ThrowIfNullOrWhiteSpace(terms.Text);
        ArgumentException.ThrowIfNullOrWhiteSpace(terms.Consequences);
        if (terms.Deadline < date || date <= ClosedThrough || terms.WarnDays < 0 || !Enum.IsDefined(terms.Target) ||
            Items.ContainsKey(terms.Id))
            throw new ArgumentException("Invalid promise or duplicate acceptance.");
        return this with { Items = Items.Add(terms.Id, new(terms, date)) };
    }

    public ImmutableArray<PromiseRecord> DueSoon(DateOnly date) =>
        [.. Items.Values.Where(p => p.Status == PromiseStatus.Pending && p.Accepted <= date &&
                p.Terms.Deadline >= date && p.Terms.Deadline.DayNumber - date.DayNumber <= p.Terms.WarnDays)
            .OrderBy(p => p.Terms.Deadline).ThenBy(p => p.Terms.Id, StringComparer.Ordinal)];

    public PoliticalPromises Observe(Act act)
    {
        var next = Fulfil(act.Id, PromiseTarget.File, act.Filed);
        foreach (var reading in act.Record)
        {
            if (reading.Division.Result != DivisionResult.NoQuorum)
                next = next.Fulfil(act.Id, PromiseTarget.Convene, reading.Date);
            if (!reading.Amendment && reading.Division.Result == DivisionResult.Accepted)
                next = next.Fulfil(act.Id, PromiseTarget.Approve, reading.Date);
        }
        if (act.Signed is DateOnly date)
            next = next.Fulfil(act.Id, PromiseTarget.Enact, date);
        return next;
    }

    public PoliticalPromises RecordExecution(string caseId, PromiseTarget action, DateOnly date)
    {
        if (action is not (PromiseTarget.IssueReview or PromiseTarget.DeliverRelief))
            throw new ArgumentException("Use the legislative record to verify a legislative act.");
        return Fulfil(caseId, action, date);
    }

    private PoliticalPromises Fulfil(string caseId, PromiseTarget target, DateOnly date)
    {
        var changes = Items;
        foreach (var (id, promise) in Items)
            if (promise.Status == PromiseStatus.Pending && promise.Terms.Case == caseId &&
                promise.Terms.Target == target && promise.Accepted <= date && date <= promise.Terms.Deadline)
                changes = changes.SetItem(id, promise with { Status = PromiseStatus.Kept, Decided = date });
        return this with { Items = changes };
    }

    public PoliticalPromises CloseDay(DateOnly date)
    {
        if (date < ClosedThrough)
            throw new ArgumentOutOfRangeException(nameof(date));
        var changes = Items;
        foreach (var (id, promise) in Items)
            if (promise.Status == PromiseStatus.Pending && promise.Terms.Deadline <= date)
                changes = changes.SetItem(id, promise with { Status = PromiseStatus.Broken, Decided = promise.Terms.Deadline });
        return this with { Items = changes, ClosedThrough = date };
    }
}
