using Nolan.Macro;
using static Nolan.Core.Winter.Economy.Settlement;

namespace Elm;

// Price indices use 100 as par. All posted values are nominal Lorans.
// Counter order is part of the pinned macro contract.
public record Line(int Id, decimal Index, decimal Need, decimal Kind, decimal Missing,
    decimal Cash, decimal Tab, decimal Gap, decimal PaidBack, decimal Balance)
{
    public decimal Sales => Cash + Tab;
    public decimal Short => Missing + Gap;
    public decimal Volume => Sales * 100 / Index;
}

public record Book(decimal Savings, decimal[] Debt)
{
    public static Book Open(decimal savings = 0) => new(savings, new decimal[5]);
    public decimal Owed => Debt.Sum();
}

public record Bill(Book Start, decimal Income, decimal Grant, Line[] Lines, decimal Extra, Book End)
{
    public decimal Need => Lines.Sum(x => x.Need);
    public decimal Sales => Lines.Sum(x => x.Sales) + Extra;
    public decimal Cash => Lines.Sum(x => x.Cash) + Extra;
    public decimal Credit => Lines.Sum(x => x.Tab);
    public decimal Returned => Lines.Sum(x => x.PaidBack);
    public decimal Collected => Cash + Returned;
    public decimal Saved => End.Savings - Start.Savings;
    public decimal Gap => Lines.Sum(x => x.Gap);
    public decimal Missing => Lines.Sum(x => x.Missing);
    public decimal Short => Gap + Missing;
    public decimal Kind => Lines.Sum(x => x.Kind);
    public void Audit()
    {
        if (End.Savings < 0 || Start.Savings + Income + Grant != End.Savings + Collected ||
            Sales != Cash + Credit || Start.Owed + Credit != Returned + End.Owed ||
            Sales - Extra + Short + Kind != Need)
            throw new InvalidOperationException("Unbalanced household.");
        foreach (var l in Lines)
        {
            if (l.Need != l.Kind + l.Sales + l.Short || l.PaidBack > Start.Debt[l.Id] ||
                l.Balance != Start.Debt[l.Id] + l.Tab - l.PaidBack ||
                l.Balance != End.Debt[l.Id]) throw new InvalidOperationException("Unbalanced counter.");
        }
    }
}

public static class Ledger
{
    public static decimal[] Par => [100,100,100,100,100];
    public static decimal[] Winter => [9,7,5,2,1];
    public static void Check(params decimal[] amounts)
    {
        if (amounts.Any(x => x < 0 || Post(x) != x)) throw new ArgumentException("Invalid posting.");
    }

    // In-kind supplies come from an independently delivered allotment. Retail stock
    // is the maximum accessible to this household before it uses that allotment.
    public static Bill Close(Book start, decimal income, decimal grant, decimal[] need,
        decimal[] prices, decimal[] available, decimal[] kind, decimal limit = 0,
        bool draw = true, bool repay = true, int priority = 0, decimal wish = 0)
    {
        if (new[]{start.Debt,need,prices,available,kind}.Any(a => a.Length != 5) ||
            prices.Any(x => x <= 0) || priority is < 0 or > 2) throw new ArgumentException();
        Check(start.Savings,income,grant,limit,wish);
        Check(start.Debt); Check(need); Check(available); Check(kind);
        int[] order = priority switch { 1 => [0,2,1,3,4], 2 => [1,2,0,4,3], _ => [1,0,2,3,4] };
        decimal wallet = income + grant + (draw ? start.Savings : 0);
        var left = Math.Max(0,limit - start.Owed);
        var lines = new Line[5];
        foreach (int i in order)
        {
            if (kind[i] > need[i]) throw new ArgumentException("Excess allotment.");
            var due = need[i] - kind[i];
            var shelf = Math.Min(due, available[i]);
            var cash = Math.Min(wallet,shelf);
            wallet -= cash;
            // The landlord does not extend shop credit.
            var tab = i == 1 ? 0 : Math.Min(left,shelf - cash);
            left -= tab;
            lines[i] = new(i,prices[i],need[i],kind[i],due-shelf,cash,tab,
                shelf-cash-tab,0,start.Debt[i]+tab);
        }
        if (repay)
            foreach (int i in order)
            {
                var paid = Math.Min(wallet,start.Debt[i]);
                wallet -= paid;
                lines[i] = lines[i] with { PaidBack=paid, Balance=lines[i].Balance-paid };
            }
        // A single discretionary item is indivisible. Keep a month's basic costs first.
        decimal extra = wallet >= wish && wallet + (draw ? 0 : start.Savings) >= need.Sum()+wish
            && lines.All(x => x.Balance == 0 && x.Short == 0) ? wish : 0;
        var end = new Book(wallet-extra+(draw ? 0 : start.Savings),lines.Select(x => x.Balance).ToArray());
        var bill = new Bill(start,income,grant,lines,extra,end);
        bill.Audit();
        return bill;
    }
}

public record Group(int Count, int Days, ReliefBatch Relief, Bill First, Bill Second);
public record Totals(decimal Pay, decimal Grant, decimal Kind, decimal Sales, decimal Cash,
    decimal Credit, decimal Saved, decimal Gap, decimal Missing, decimal Repaid, decimal Owed,
    decimal Collected, int ShortHomes, decimal Savings, decimal Funded)
{
    public decimal Short => Gap + Missing;
}

public static class Hundred
{
    public static Roll Run(bool even, int aid, bool tab, bool scarcity, int technique, bool collect)
    {
        if (aid is < 0 or > 9 || technique is < 0 or > 3) throw new ArgumentException();
        int order = technique switch { 2 => 1250, 3 => 1500, _ => 1000 };
        int days = order * 400 / 1000 * (technique == 0 ? 100 : 80) / 100;
        // Rotate whole shifts among the selected workers. Track the remainder separately.
        int hired = even ? 100 : 80;
        int low = 20 + days / hired;
        int extra = days % hired;
        var groups = new List<Group>();
        Add(hired-extra, low, false);
        Add(extra, low+1, false);
        Add(100-hired,20,true);
        void Add(int count,int shifts,bool listed)
        {
            if (count == 0) return;
            if (listed && aid == 6) { Make(10,true); Make(10,false); }
            else Make(count,true);
            void Make(int n,bool pickup)
            {
                decimal quota = aid == 1 ? .8m : listed && aid is not (0 or 7) ? 4 : 0;
                var stage = aid switch { 3 => 3, 4 => 4, 5 => 5, 6 when !pickup => 5,
                    8 => 1, 9 => 2, _ => 6 };
                var relief = new ReliefBatch(quota,stage>=2 ? quota:0,stage>=3 ? quota:0,
                    stage>=4 ? quota:0,stage>=5 ? quota:0,stage>=6 ? quota:0).Check();
                var stock = Ledger.Winter;
                if (scarcity) stock[2] -= 4;
                var kind = new decimal[5];
                if (listed && aid == 7) kind[2] = 4;
                var first = Ledger.Close(Book.Open(),shifts,relief.Claimed,Ledger.Winter,Ledger.Par,
                    stock,kind,tab ? 4 : 0);
                var late = collect && aid == 4 ? relief.Deliver(quota,quota).Claimed : 0;
                var second = Ledger.Close(first.End,24,late,Ledger.Winter,Ledger.Par,Ledger.Winter,new decimal[5]);
                groups.Add(new(n,shifts,relief,first,second));
            }
        }
        Totals Sum(bool next)
        {
            decimal S(Func<Bill,decimal> f) => groups.Sum(g => g.Count * f(next ? g.Second : g.First));
            return new(S(b=>b.Income),S(b=>b.Grant),S(b=>b.Kind),S(b=>b.Sales),S(b=>b.Cash),
                S(b=>b.Credit),S(b=>b.Saved),S(b=>b.Gap),S(b=>b.Missing),S(b=>b.Returned),
                S(b=>b.End.Owed),S(b=>b.Collected),groups.Where(g=>(next ? g.Second : g.First).Short>0)
                    .Sum(g=>g.Count),S(b=>b.End.Savings),Enumerable.Range(0,5).Sum(i=>
                    Math.Min(S(b=>b.Lines[i].Sales),S(b=>b.Lines[i].Cash+b.Lines[i].PaidBack))));
        }
        return new Roll(order,days,groups,Sum(false),Sum(true));
    }
    public record Roll(int Order, int Days, List<Group> Groups, Totals First, Totals Second);
}
