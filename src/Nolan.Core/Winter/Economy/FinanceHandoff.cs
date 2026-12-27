using System.Collections.Immutable;
using Nolan.Core.Finance;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Core.Winter.Economy;

/// <summary>下一年度先列经常与法定义务，再在可选需求间分配。三档只改变谁拟稿，均须议会通过。</summary>
public readonly record struct BudgetRequest(BudgetItem Item, decimal Committed, decimal Requested);
public sealed record BudgetDraft(BudgetPlan Amounts, decimal Unallocated, decimal Unfunded)
{
    public BudgetPlan? Enact(bool adopted, bool enacted) =>
        adopted && enacted && Unfunded == 0 ? Amounts : null;

    public static BudgetDraft Prepare(decimal available, IEnumerable<BudgetRequest> requests,
        FinanceParticipation participation, BudgetItem? priority = null, IReadOnlyDictionary<BudgetItem, decimal>? manual = null)
    {
        AmountsRequired(available);
        var items = requests.OrderBy(x => x.Item).ToArray();
        var offices = items.ToDictionary(x => x.Item);
        decimal minimum = 0;
        foreach (var item in items)
        {
            AmountsRequired(item.Committed, item.Requested);
            if (item.Committed > item.Requested) throw new ArgumentException("Requests must include prior commitments.");
            minimum += item.Committed;
        }
        if (manual != null && participation.Mode != FinanceMode.Manual)
            throw new InvalidOperationException("Line editing unavailable in this mode.");
        if (priority != null && (participation.Mode is null or FinanceMode.Managed || !offices.ContainsKey(priority.Value)))
            throw new InvalidOperationException("Priority setting unavailable.");
        var amounts = items.ToDictionary(x => x.Item, x => x.Committed);
        decimal room = Math.Max(0, available - minimum);
        if (manual != null)
        {
            foreach (var (key, edited) in manual)
            {
                AmountsRequired(edited);
                if (!offices.TryGetValue(key, out var item) || edited < item.Committed || edited - item.Committed > room)
                    throw new InvalidOperationException("Invalid appropriation.");
                amounts[key] = edited;
                room -= edited - item.Committed;
            }
        }
        else
        {
            // 自动档先保法定到期支出，其余按生活、建设和常态部门需求顺序；宏观档可提前一个大类。
            foreach (var item in items.OrderBy(x => x.Item == priority ? 0 : x.Item switch
            {
                BudgetItem.Interest => 1, BudgetItem.Relief => 2, BudgetItem.Works => 3, _ => 4
            }))
            {
                var granted = Math.Min(room, item.Requested - item.Committed);
                amounts[item.Item] += granted;
                room -= granted;
            }
        }
        return new(new(items.ToDictionary(x => x.Item, x => new Allocation(amounts[x.Item], x.Committed))),
            room, Math.Max(0, minimum - available));

        static void AmountsRequired(params ReadOnlySpan<decimal> values) => Settlement.Amounts(values);
    }
}

public enum RescuePriority { Depositors, Payroll, Lending }
public sealed record BankCase(string Id, FinanceOrigin Origin, FinanceSeverity Severity,
    BankLedger Bank, decimal Withdrawals, decimal Collateral, decimal AuthorizedFacility,
    RescuePriority? Priority = null, bool Paid = false)
{
    // 工资和商户结算已包含在提款总额中。其余按普通储户计算。
    public decimal WagesDue { get; init; }
    public decimal BusinessDue { get; init; }
    public decimal ResidentsDue => Withdrawals - WagesDue - BusinessDue;
    public decimal ResidentsPaid { get; init; }
    public decimal WagesPaid { get; init; }
    public decimal BusinessPaid { get; init; }
    public decimal Outstanding => Withdrawals - ResidentsPaid - WagesPaid - BusinessPaid;
}

/// <summary>同一案号保留已发生的提款与政治选择。降档只移交未办事项，不重办已经结清的操作。</summary>
public sealed record BankDesk
{
    public FinanceParticipation Participation { get; private init; } = FinanceParticipation.Unopened;
    public ImmutableDictionary<string, BankCase> Cases { get; private init; } = ImmutableDictionary<string, BankCase>.Empty;

    public FinanceResponse Response(string id)
    {
        var item = Cases[id];
        return item.Paid ? FinanceResponse.Background :
            Participation.RespondTo(item.Origin, item.Severity, nationalPolicy: true);
    }

    public BankDesk Register(BankCase item)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(item.Id);
        item.Bank.Validate();
        Amounts(item.Withdrawals, item.Collateral, item.AuthorizedFacility, item.WagesDue, item.BusinessDue,
            item.ResidentsDue, item.ResidentsPaid, item.WagesPaid, item.BusinessPaid);
        if (item.Withdrawals > item.Bank.Deposits || item.Outstanding != item.Withdrawals ||
            item.Paid || Cases.ContainsKey(item.Id))
            throw new InvalidOperationException("Invalid or duplicate intervention.");
        var next = this with { Cases = Cases.Add(item.Id, item) };
        return next.Automatic(item.Id);
    }

    public BankDesk Select(FinanceMode mode)
    {
        var changed = this with { Participation = Participation.Select(mode) };
        foreach (var id in Cases.Keys.Order(StringComparer.Ordinal)) changed = changed.Automatic(id);
        return changed;
    }

    public BankDesk Choose(string id, RescuePriority choice)
    {
        var item = Cases[id];
        if (!Enum.IsDefined(choice) || item.Paid || item.Priority != null || Response(id) == FinanceResponse.Background)
            throw new InvalidOperationException("Choice unavailable or locked.");
        var chosen = this with { Cases = Cases.SetItem(id, item with { Priority = choice }) };
        return chosen.Automatic(id);
    }

    public BankDesk Pay(string id, decimal requestedLimit)
    {
        if (Participation.Mode != FinanceMode.Manual) throw new InvalidOperationException("This payment is delegated.");
        var item = Cases[id];
        if (item.Paid) return this;
        if (item.Priority == null && Response(id) == FinanceResponse.Takeover)
            throw new InvalidOperationException("Choose the political direction first.");
        return Settle(item, Math.Min(item.AuthorizedFacility, Nonnegative(requestedLimit)));
    }

    private BankDesk Automatic(string id)
    {
        var item = Cases[id];
        if (item.Paid || Participation.Mode == FinanceMode.Manual && Response(id) != FinanceResponse.Background)
            return this;
        if (Response(id) is FinanceResponse.Takeover or FinanceResponse.PolicyChoice && item.Priority == null)
            return this;
        return Settle(item, item.AuthorizedFacility);
    }

    private BankDesk Settle(BankCase item, decimal limit)
    {
        decimal liquid = Math.Min(item.Outstanding, item.Bank.Cash + Math.Min(limit, item.Collateral));
        if (liquid == 0 && item.Outstanding > 0) return this;
        var paid = item.Bank.Assist(item.Collateral, limit, liquid);
        var borrowed = paid.OfficialLoan - item.Bank.OfficialLoan;
        decimal available = liquid;
        decimal residents = item.ResidentsPaid, payroll = item.WagesPaid, commerce = item.BusinessPaid;
        if (item.Priority == RescuePriority.Payroll) payroll += Allocate(item.WagesDue - payroll);
        if (item.Priority == RescuePriority.Lending) commerce += Allocate(item.BusinessDue - commerce);
        residents += Allocate(item.ResidentsDue - residents);
        payroll += Allocate(item.WagesDue - payroll);
        commerce += Allocate(item.BusinessDue - commerce);
        var updated = item with
        {
            Bank = paid, Paid = liquid == item.Outstanding, AuthorizedFacility = item.AuthorizedFacility - borrowed,
            Collateral = item.Collateral - borrowed, ResidentsPaid = residents, WagesPaid = payroll, BusinessPaid = commerce
        };
        return this with { Cases = Cases.SetItem(item.Id, updated) };

        decimal Allocate(decimal obligation)
        {
            var paidPart = Math.Min(obligation, available);
            available -= paidPart;
            return paidPart;
        }
    }
}
