using Nolan.Core.Rules;
using static Nolan.Core.Winter.Office.AdministrativeDesk;
using static Nolan.Core.Winter.Office.ChancellorTrialData;

namespace Nolan.Core.Winter.Office;

/// <summary>各时刻从 1028 年元旦起算。办理期间只推进已作决定的工作，未决的法案、付款和现场命令不自动通过。</summary>
internal sealed partial class ElmConflictSession
{
    private static readonly long Start = DecreeSession.At(new(1035, 11, 6)) + 18 * 60;
    private static readonly long OrdinaryAt = Start + 15 * 60;
    private static readonly long StartedBefore = Start - 11 * Day + 60;
    // 每次构造公文都会深拷在任记录。静态底档本身从不接受新的决定。
    private static readonly Lazy<ChancellorTenure> BeforeHearing = new(() => Seated(promise: false));
    private const int OpeningCash = 12_000, OpeningPoints = 30, Compensation = 2000;
    private readonly DecreeSession _court;
    private readonly ChancellorDocument? _ordinary;
    private readonly Cabinet _routine = new([
        new(Agenda.Routine, Proposal.CollectReports, Ministry.Interior, 10 * Day, Confirm: true)
    ], []);
    private readonly RuleSession _funds = new([
        new("cash", OpeningCash, Growth: 60, PeriodMinutes: Day),
        new("production", 0, Growth: 30, PeriodMinutes: Day),
        new("payroll", 0, Growth: 40, PeriodMinutes: Day),
        new("rail", 0, Growth: 12, PeriodMinutes: Day),
        new("politics", OpeningPoints, Growth: .25m, PeriodMinutes: Day)
    ], Start);
    private readonly HashSet<string> _costs = [];
    private long Now => _court.Minute;
    private long _crisisWork;
    private long? _runningSince;
    private decimal _normalFees, _emergencyFees, _cityCosts;
    private decimal Money(string id) => _funds.Capture().Balances[id];
    private bool Secondary => _court.SecondFocusEnabled;
    private bool Lost => _court.LostAt.HasValue;
    private static string Stamp(long minute) => FormattableString.Invariant(
        $"{DecreeSession.DateAt(minute):yyyy.MM.dd} {minute % Day / 60:00}:{minute % 60:00}");

    internal ElmConflictSession(ElmConflictInput input)
    {
        _input = input;
        _stage = input.CourtWin ? "court" : "reply";
        if (input.Mandate == 1)
        {
            // 先前办完的另一份复核令正等呈签。沿用 §39 的法定副署范围和固定判定样本。
            _ordinary = new(BeforeHearing.Value, Start - 70L * Day, seed: 1);
            _ordinary.AdvanceTo(Start);
            Require(_ordinary.Present());
            _court = _ordinary.Tenure.Court;
        }
        else
        {
            _court = input.Mandate == 2
                ? WinterOffice.InheritWithdrawal(Start - Day)
                : Administration(Start - Day, true);
            _court.AdvanceTo(Start);
        }
        _routine.AdvanceTo(Start);
        Require(_routine.Convene(Sitting.Standing, _court.Desk.Chair) &&
            _routine.Adopt(Proposal.CollectReports, _court.Desk.Chair, true, true));
        _routine.HandOver(_court.Desk.Mandate);
    }

    private void ChargeCity(string id, int amount)
    {
        Require(_costs.Add(id) &&
            _funds.Apply(new() { Costs = [new("politics", amount)] }).Success);
        _cityCosts += amount;
    }

    private void Advance(long target)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(target, Now);
        if (Now < OrdinaryAt && OrdinaryAt <= target)
        {
            Elapse(OrdinaryAt);
            Require(Lost ? _routine.SignAtCourt(Agenda.Routine) : _routine.Confirm(Agenda.Routine, _court.Desk.Chair));
            if (_ordinary != null)
                Require(_ordinary.SystemReview(_input.Risk ? ResponseMode.Contested : ResponseMode.Automatic));
        }
        if (_cityDue is long due && Now < due && due <= target && !_cityDelivered)
        {
            Elapse(due);
            _cityBroken = true;
            Require(_court.Trust.Learn(Observer.House, "elm-overdue", due, -2));
        }
        Elapse(target);
    }

    private void Elapse(long target)
    {
        if (target == Now) return;
        // 施工自听证前已合法开工。最长路线也在 180 日合同期内。
        if (target > Start + 180L * Day) throw new InvalidOperationException("试算超出铁路合同期。");
        var costs = new List<ActiveCost>
        {
            new(new("cash", Upkeep: 40, PeriodMinutes: Day), Start),
            new(new("cash", Upkeep: 12, PeriodMinutes: Day), Start)
        };
        var before = Money("politics");
        var newDays = (target - Start) / Day - (Now - Start) / Day;
        if (_takeover is null)
        {
            costs.Add(new(new("politics", Upkeep: ChancellorDraft.PrimaryCost, PeriodMinutes: Day), StartedBefore));
            if (Secondary)
                costs.Add(new(new("politics", Upkeep: ChancellorDraft.SecondaryCost, PeriodMinutes: Day), StartedBefore));
        }
        else if (_runningSince is long active)
        {
            costs.Add(new(new("politics", Upkeep: ChancellorDraft.PrimaryCost, PeriodMinutes: Day), active));
            _crisisWork += target - Now;
        }
        Require(_funds.AdvanceTo(target, [.. costs], SettlementOrder.GrowthFirst).Success);
        decimal upkeep = before + newDays * .25m - Money("politics");
        if (_takeover == null) _normalFees += upkeep;
        else _emergencyFees += upkeep;
        if (_ordinary != null) _ordinary.AdvanceTo(target);
        else _court.AdvanceTo(target);
        _routine.AdvanceTo(target);
    }
}
