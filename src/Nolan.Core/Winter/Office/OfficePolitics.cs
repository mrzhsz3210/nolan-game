using Nolan.Core.Chance;

namespace Nolan.Core.Winter.Office;

/// <summary>日期只规定窗口。关键事件由剧情提供，三方信任沿用原记录，不因窗口开启而重置。</summary>
public sealed class OfficePolitics
{
    public DateOnly? Tension { get; private set; }
    public DateOnly? Caution { get; private set; }
    public DateOnly? Rupture { get; private set; }
    public OfficePolitics Fork() => (OfficePolitics)MemberwiseClone();

    public bool IntroduceTension(DateOnly date, bool storyEvent)
    {
        if (!storyEvent || Tension.HasValue || date.Year is < 1032 or > 1033) return false;
        Tension = date;
        return true;
    }

    public bool BeginCaution(DateOnly date, bool storyEvent)
    {
        if (!storyEvent || Caution.HasValue || !Tension.HasValue || date < Tension || Rupture.HasValue) return false;
        Caution = date;
        return true;
    }

    public bool Break(DateOnly date, bool storyEvent, bool politicalConditions)
    {
        if (!storyEvent || !politicalConditions || !Tension.HasValue || Rupture.HasValue ||
            date < Caution || date.Year is < 1035 or > 1036) return false;
        Rupture = date;
        return true;
    }

    public void Apply(AdministrativeDesk desk, IrenaMandate authority, DateOnly today, bool warrant) =>
        desk.SetMandate(authority, Rupture <= today, warrant);
}

/// <summary>
/// 剧情预设的利益交换。交付额外人手和履行对经办人的承诺分开。
/// 只能影响有裁量的处分，正式结论、款项和以前的来报均不改写。
/// </summary>
public sealed class CaseFavor
{
    private readonly string _caseId;
    private readonly int _assistance;
    private readonly int _cost;
    private decimal _exposure;

    public CaseFavor(string caseId, int extraStaff, int cost)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
        ArgumentOutOfRangeException.ThrowIfLessThan(extraStaff, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(cost, 1);
        _caseId = caseId;
        _assistance = extraStaff;
        _cost = cost;
    }

    public long? AcceptedAt { get; private set; }
    public bool HasWrittenExchange { get; private set; }
    public int StaffReceived { get; private set; }
    public bool PromisedWarning => AcceptedAt.HasValue;
    public bool Honoured { get; private set; }
    public int Price(IntegrityCampaign campaign) => campaign.InForce ? checked(2 * _cost) : _cost;

    public bool Accept(Inspectorate office, AdministrativeDesk desk, IntegrityCampaign campaign,
        bool reformProhibits, bool writtenRecord)
    {
        if (AcceptedAt.HasValue || reformProhibits || !desk.Mandate.Holds(Power.Issue) ||
            office.File(_caseId) is not { Request.Major: true, Request.Senior: false, Suspended: false,
                Recused: false, Disposition: null, Status: Finding.Open } file ||
            file.Request.Subject == Subject.Municipality || !desk.SpendForStory(_caseId, Price(campaign))) return false;
        AcceptedAt = desk.Minute;
        HasWrittenExchange = writtenRecord;
        StaffReceived = _assistance;
        _exposure = campaign.InForce ? 60m : 25m;
        return true;
    }

    public bool Fulfil(Inspectorate office, IrenaMandate authority)
    {
        if (!PromisedWarning || Honoured || !authority.Holds(Power.Issue) ||
            !office.DisposeCase(_caseId, DecisionMaker.Principal, Sanction.Warning)) return false;
        Honoured = true;
        return true;
    }

    // 只处理指定调查取得的记录，不因信任变化或重复查看生成新线索。
    public bool Trace(ChanceSession session, long minute, bool lawfulInquiry)
    {
        if (!lawfulInquiry || !HasWrittenExchange || AcceptedAt is not { } signed || minute < signed) return false;
        session.TryResolve(new ChanceId(_caseId, "case-deal"), _exposure, out var result);
        return result.Succeeded;
    }

    public bool Disclose(ChanceSession session, long minute, bool lawfulInquiry, OfficeTrust trust, Observer audience)
    {
        if (!Trace(session, minute, lawfulInquiry)) return false;
        return trust.Learn(audience, $"case-deal-{_caseId}", minute, Honoured ? -5 : -3);
    }
}
