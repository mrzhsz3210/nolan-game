using System.Collections.Immutable;
using System.Globalization;
using Nolan.Core.Assembly;

namespace Nolan.Core.Winter.Office;

public enum HouseQuestion { Ordinary, Reform, RemoveMinister, RemoveGovernment, RestoreGovernment }
public enum Division { Yes, No, Abstain, Absent }
public sealed record DeputyVoice(string Member, Division? Declared, Division? Promised, Division Actual);

/// <summary>对照用逐席表决簿。整张票按当时的在任名单冻结，保证票也须本人到会。</summary>
public sealed class OfficeRoll
{
    // 与白榆政治试案同一份名册。第十七席属于审计派，第三十席是上游选区的独立议员。
    internal const string AuditDeputy = "member-17", IndependentDeputy = "member-30";

    public OfficeRoll(HouseQuestion question, AssemblyRoster roster, IEnumerable<DeputyVoice> rows)
    {
        if (!Enum.IsDefined(question)) throw new ArgumentOutOfRangeException(nameof(question));
        Question = question;
        Votes = [.. rows];
        if (Votes.Length != roster.IncumbentCount || Votes.Any(v => !Enum.IsDefined(v.Actual) ||
            v.Declared is not (null or Division.Yes or Division.No) ||
            v.Promised is not (null or Division.Yes or Division.No) ||
            v.Promised != null && v.Actual != Division.Absent && v.Actual != v.Promised))
            throw new ArgumentException("每名在任议员须有一份有效记录。", nameof(rows));
        // 包括缺席者在内逐一核对在任身份、重号和漏登，再算实际开议人数。
        roster.CheckAttendance(Votes.Select(v => v.Member));
        Sitting = roster.CheckAttendance(Votes.Where(v => v.Actual != Division.Absent).Select(v => v.Member));
        var kind = question == HouseQuestion.Reform ? AssemblyMatter.MajorInstitutionalReform : AssemblyMatter.Ordinary;
        Threshold = roster.IncumbentCount / 2 + 1;
        Decision = !Sitting.HasQuorum(kind) ? CentralDecision.NoQuorum :
            IsConfidence ? Yes >= Threshold ? CentralDecision.Passed : CentralDecision.Rejected :
            Yes == 0 && No == 0 ? CentralDecision.Abstention :
            Yes == No ? CentralDecision.Tie : Yes > No ? CentralDecision.Passed : CentralDecision.Rejected;
    }

    public HouseQuestion Question { get; }
    public bool IsConfidence => Question is HouseQuestion.RemoveMinister or HouseQuestion.RemoveGovernment or HouseQuestion.RestoreGovernment;
    public ImmutableArray<DeputyVoice> Votes { get; }
    public AssemblyAttendance Sitting { get; }
    public int Threshold { get; }
    public int Yes => Votes.Count(v => v.Actual == Division.Yes);
    public int No => Votes.Count(v => v.Actual == Division.No);
    public int Abstained => Votes.Count(v => v.Actual == Division.Abstain);
    public int Absent => Votes.Length - Sitting.PresentCount;
    public CentralDecision Decision { get; private set; }
    public bool? CastingVote { get; private set; }
    public string Result => $"在任 {Votes.Length} 人，{Yes} 赞成、{No} 反对、{Abstained} 弃权、{Absent} 缺席。";

    public bool DecideTie(bool support)
    {
        if (IsConfidence || Decision != CentralDecision.Tie) return false;
        CastingVote = support;
        Decision = support ? CentralDecision.Passed : CentralDecision.Rejected;
        return true;
    }

    // 同一组独立样本。成员编号与白榆议会中的 46 人一致，不把座位号当作个人保证。
    public static OfficeRoll Winter(HouseQuestion question, AssemblyRoster roster, bool backing = false,
        bool sparse = false, string? guarantee = null, bool skipPromisor = false)
    {
        DeputyVoice Read(string member)
        {
            if (!member.StartsWith("member-", StringComparison.Ordinal) ||
                !int.TryParse(member.AsSpan("member-".Length), NumberStyles.None, CultureInfo.InvariantCulture,
                    out int number) || number is < 1 or > 46)
                return new(member, null, null, Division.Abstain);
            bool yes = question switch
            {
                HouseQuestion.RestoreGovernment => number is >= 23 and <= 43 or 45 or 46 || backing && member == AuditDeputy,
                HouseQuestion.RemoveGovernment or HouseQuestion.RemoveMinister => number <= 23 || !backing && member == IndependentDeputy,
                _ => number <= 23 || backing && member == IndependentDeputy
            };
            var intention = yes ? Division.Yes : Division.No;
            Division? promised = member == guarantee ? intention : null;
            var actual = promised != null && skipPromisor || sparse && number > 30 ? Division.Absent :
                sparse && number == 30 && promised == null ? Division.Abstain : intention;
            return new(member, number is <= 12 or >= 38 ? intention : null, promised, actual);
        }
        return new(question, roster, roster.Seats.Values.Where(s => s.MemberId != null).Select(s => Read(s.MemberId!)));
    }
}
