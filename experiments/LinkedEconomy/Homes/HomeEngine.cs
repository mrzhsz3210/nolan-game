using Elm;
using Nolan.Macro;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Nolan.Linked;

/// <summary>只结算指定行业的临工家庭。所有金额为洛朗，组账与回单精确到赫勒。</summary>
public static partial class HomeEngine
{
    private const decimal HeavyWeight = 1.2m;
    private const decimal TradeLimit = 4m; // 每户试设赊购总上限，尚未还清的旧账占用额度。
    private const int Counters = 5;

    // 组别随账携带。本轮不迁户，不能把上月的储蓄或欠款分给不同的一批人。
    private sealed record Carry : Book
    {
        public Carry(Roster roster, int month, bool heavy, Book book)
            : base(book.Savings, [.. book.Debt])
        {
            Roster = roster;
            Month = month;
            Heavy = heavy;
        }

        public Roster Roster { get; }
        public int Month { get; }
        public bool Heavy { get; }
    }

    public static HomeState Open(Roster roster)
    {
        ValidateRoster(roster);
        return new(0, roster.City, new Carry(roster, 0, true, Book.Open()),
            new Carry(roster, 0, false, Book.Open()));
    }

    public static HomeMonth Close(HomeState previous, HomeInput input, Choices plan)
    {
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(plan);
        var r = input.Roster;
        var p = input.Policy;
        ValidateRoster(r);
        ArgumentNullException.ThrowIfNull(p);
        if (p.City != r.City || previous.City != r.City || p.Month is < 1 or > 24 ||
            previous.Month != p.Month - 1 || input.Workdays < 0 || !Enum.IsDefined(plan.Priority))
            throw new ArgumentException("Wrong city, month, workdays or payment priority.");
        ValidateBook(previous.Heavy, r, previous.Month, true);
        ValidateBook(previous.Other, r, previous.Month, false);
        if (input.Needs is not { Length: Counters } || input.Shelf is not { Length: Counters } ||
            input.Indices is not { Length: Counters } || input.Indices.Any(i => i <= 0) ||
            p.Relief is null || p.Mutual is null) throw new ArgumentException("Invalid household inputs.");
        Ledger.Check(input.Needs);
        Ledger.Check(input.Shelf);
        Ledger.Check(input.CashPay, p.Relief.Heavy, p.Relief.Other, p.Mutual.Heavy, p.Mutual.Other);

        // 两组同一行业、同一雇约。工日保留精度，发薪以企业实付为准，不再按停工或延付扣一次。
        int others = r.Workers - r.Heavy;
        decimal heavyDays = input.Workdays * r.Heavy / r.Workers;
        var pay = Split(input.CashPay, r.Heavy, others);
        decimal weight = r.Heavy * HeavyWeight;
        var need = new[] { new decimal[Counters], new decimal[Counters] };
        var shelf = new[] { new decimal[Counters], new decimal[Counters] };
        for (int i = 0; i < Counters; i++)
        {
            // 先分可得与不可得两部分，再还原需要。分别保住两笔总额，包括最后一赫勒。
            decimal stock = Math.Min(input.Needs[i], input.Shelf[i]);
            var offered = Split(stock, weight, r.Workers - weight);
            var absent = Split(input.Needs[i] - stock, weight, r.Workers - weight);
            for (int g = 0; g < 2; g++)
            {
                shelf[g][i] = offered[g];
                need[g][i] = offered[g] + absent[g];
            }
        }

        GroupMonth Settle(int g, int count, decimal days, Book start, decimal relief, decimal mutual)
        {
            var bill = Buy(start, pay[g], relief + mutual, need[g], shelf[g], input.Indices,
                plan.Credit ? TradeLimit * count : 0, plan.Priority);
            return new(count, days, pay[g], relief, mutual, bill);
        }

        var heavy = Settle(0, r.Heavy, heavyDays, previous.Heavy, p.Relief.Heavy, p.Mutual.Heavy);
        var other = Settle(1, others, input.Workdays - heavyDays, previous.Other, p.Relief.Other, p.Mutual.Other);
        var end = new HomeState(p.Month, p.City, new Carry(r, p.Month, true, heavy.Bill.End),
            new Carry(r, p.Month, false, other.Bill.End));
        var receipts = new Purchase[Counters];
        for (int i = 0; i < Counters; i++)
        {
            var a = heavy.Bill.Lines[i];
            var b = other.Bill.Lines[i];
            var ticket = new Purchase(p.City, p.Month, (Counter)i, input.Indices[i], a.Sales + b.Sales,
                a.Cash + b.Cash, a.Tab + b.Tab, a.PaidBack + b.PaidBack, a.Gap + b.Gap, a.Missing + b.Missing);
            if (ticket.Sales + ticket.CashGap != Math.Min(input.Needs[i], input.Shelf[i]) ||
                ticket.Sales + ticket.CashGap + ticket.MissingGoods != input.Needs[i] ||
                ticket.Sales != ticket.Cash + ticket.CreditSales ||
                previous.Heavy.Debt[i] + previous.Other.Debt[i] + ticket.CreditSales - ticket.Repaid
                    != end.Heavy.Debt[i] + end.Other.Debt[i])
                throw new InvalidOperationException("Unbalanced household receipt.");
            receipts[i] = ticket;
        }
        return new(end, heavy, other, receipts);
    }

    // 始终先付房租、食品、取暖。只改变日用与修补的次序，包括还旧账的次序。
    // 在副本上交换两个柜台，结账后按原序交回。Ledger 默认顺序还保留房租不可赊的约束。
    private static Bill Buy(Book start, decimal wage, decimal grant, decimal[] need, decimal[] stock,
        decimal[] indices, decimal limit, PaymentOrder order)
    {
        bool repairs = order == PaymentOrder.Repairs;
        T[] Ordered<T>(T[] source)
        {
            T[] values = [.. source];
            if (repairs) (values[3], values[4]) = (values[4], values[3]);
            return values;
        }
        var opening = new Book(start.Savings, Ordered(start.Debt));
        var bill = Ledger.Close(opening, wage, grant, Ordered(need), Ordered(indices), Ordered(stock),
            new decimal[Counters], limit);
        if (!repairs) return bill;

        var lines = Ordered(bill.Lines);
        lines[3] = lines[3] with { Id = 3 };
        lines[4] = lines[4] with { Id = 4 };
        var restored = bill with
        {
            Start = new Book(start.Savings, [.. start.Debt]),
            End = new Book(bill.End.Savings, Ordered(bill.End.Debt)),
            Lines = lines
        };
        restored.Audit();
        return restored;
    }

    private static void ValidateRoster(Roster r)
    {
        ArgumentNullException.ThrowIfNull(r);
        if (r.City is not (Sites.ElmCity or Sites.ForgeCity) || r.Heavy <= 0 ||
            r.Heavy * HeavyWeight >= r.Workers)
            throw new ArgumentException("Expected two nonempty household groups in a linked city.");
        Ledger.Check(r.StandardPay);
    }

    private static void ValidateBook(Book book, Roster r, int month, bool heavy)
    {
        if (book is not Carry c || c.Month != month || c.Heavy != heavy || c.Roster.City != r.City ||
            c.Roster.Workers != r.Workers || c.Roster.Heavy != r.Heavy)
            throw new ArgumentException("Use the previous end book for this roster, month and group.");
    }
}
