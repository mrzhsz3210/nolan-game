using System.Collections.Immutable;

namespace Nolan.Core.Winter.Office;

public enum DetailOfFile { CheckBalance, ConsultCity, ExplainRefusal, FileEvidence }
public sealed record InheritedDetail(long At, DetailOfFile Detail);
public sealed record FileAtMinute(long At, ImmutableArray<Endorsement> Stamps, long? EffectiveAt,
    ReliefText? Applied, int PrestigeCharged, decimal Paid, bool CanStillChoose);

/// <summary>
/// 在伊蕾娜篇查阅御前篇留下的同一份公文。签署日期、拒绝、颁行、钱款和开销归原件所有。
/// 只给开放事项创建新的可写副本，锁定的决定只允许补充经过。
/// </summary>
public sealed class DocumentInheritance
{
    private readonly ChancellorDocument _source;
    private readonly bool _effectOnly;
    private bool _carried;
    public long Minute { get; private set; }
    public ImmutableArray<InheritedDetail> Notes { get; private set; } = [];

    public DocumentInheritance(ChancellorDocument established, bool effectOnly = false)
    {
        ArgumentNullException.ThrowIfNull(established);
        if (!established.Completed || effectOnly && established.EffectiveAt == null ||
            established.Stage != DocumentStep.Direction && established.Stamps.IsEmpty)
            throw new ArgumentException("需要明确的政策方向、签署记录或施行事实。", nameof(established));
        _source = established.Fork();
        _effectOnly = effectOnly;
        Minute = _source.CompletedAt;
    }

    public FileAtMinute Read()
    {
        long? effective = _source.EffectiveAt <= Minute ? _source.EffectiveAt : null;
        ImmutableArray<Endorsement> visible = _effectOnly ? [] : [.. _source.Stamps.Where(s => s.At <= Minute)];
        return new(Minute, visible, effective, effective.HasValue ? _source.Text : null,
            _source.Stamps.Where(s => s.At <= Minute).Sum(s => s.PrestigeSpent),
            _source.Transfers.Where(t => t.At <= Minute).Sum(t => t.Amount),
            !_carried && _source.Stage == DocumentStep.Direction);
    }

    public void AdvanceTo(long at)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(at, Minute);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(at, _source.Minute);
        Minute = at;
    }

    public ChancellorDocument? TakePen()
    {
        if (!Read().CanStillChoose || Minute != _source.Minute) return null;
        _carried = true;
        return _source.Fork();
    }

    public bool Supplement(DetailOfFile detail)
    {
        if (!Enum.IsDefined(detail) || _carried || Notes.Any(n => n.Detail == detail)) return false;
        bool allowed = detail switch
        {
            DetailOfFile.ExplainRefusal or DetailOfFile.FileEvidence =>
                Read().Stamps.Any(s => s.Result == Disposition.Refused),
            DetailOfFile.ConsultCity => _source.Tenure.PromiseAt <= Minute,
            _ => true
        };
        if (!allowed) return false;
        Notes = Notes.Add(new(Minute, detail));
        return true;
    }
}
