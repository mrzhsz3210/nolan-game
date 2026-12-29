namespace Nolan.EmpireEconomy.Desk;

/// <summary>列顺序固定。0 全国，随后各城、各业，再按城市优先排城内行业。小计在服务端按十进制计算。</summary>
internal sealed record Leaf(int Month, Dictionary<string, decimal[]> Values)
{
    public const int Cities = 20, Trades = 16, Months = 240;
    public const int FirstTrade = 1 + Cities, FirstCell = FirstTrade + Trades;
    public static int Cell(int city, int trade) => FirstCell + city * Trades + trade;

    // 第 21 章顺序。未推断地理位置。城名取本局引擎的实际顺序。
    public static readonly string[] Names =
    [
        "种植业", "畜牧业", "林业", "采矿与制盐业", "农林产品加工业", "轻工业",
        "重工业与机械制造业", "法术工业", "建筑与公共工程业", "商业与贸易", "运输与仓储业",
        "金融业", "生活服务业", "教育、医疗与社会工作", "专业与文化服务业", "公共行政与国防"
    ];

    public decimal At(string key, int index = 0) => Values[key][index];

    public static Leaf Close(Book book)
    {
        if (book.Cities.Length != Cities || book.Cities.Where((x,c) => x.Id != c || x.Firms.Length != Trades ||
            x.Firms.Where((f,k) => f.K != k || f.C != c).Any()).Any())
            throw new InvalidOperationException("城市或行业的顺序与年鉴不一致。");
        var values = new Dictionary<string, decimal[]>();
        void Firms(string key, Func<Firm, decimal> read, Func<Firm,decimal>? weight=null)
        {
            var col = new decimal[FirstCell + Cities * Trades];
            var weights = weight==null ? null : new decimal[FirstCell];
            foreach (var town in book.Cities)
            foreach (var f in town.Firms)
            {
                var value = read(f);
                col[Cell(f.C,f.K)] = value;
                if (weight!=null && weights!=null)
                {
                    var w=weight(f);
                    weights[1+f.C]+=w;
                    weights[FirstTrade+f.K]+=w;
                    weights[0]+=w;
                    value*=w;
                }
                col[1+f.C] += value;
                col[FirstTrade+f.K] += value;
                col[0] += value;
            }
            if (weights!=null)
                for (int i=0; i<FirstCell; i++)
                    col[i] = weights[i] == 0 ? 0 : decimal.Round(col[i] / weights[i], 8);
            values.Add(key, col);
        }
        void Places(string key, Func<Town, decimal> read)
        {
            var col = new decimal[1+Cities];
            foreach (var t in book.Cities)
            {
                col[1+t.Id] = read(t);
                col[0] += col[1+t.Id];
            }
            values.Add(key, col);
        }
        void Total(string key, decimal n) => values.Add(key,[n]);

        var arcana=book.Cities.SelectMany(t=>t.Firms.Select(f=>ArcanaModule.Read(book,f))).ToArray();
        ArcanaReading Crew(Firm f)=>arcana[f.C*Trades+f.K];
        decimal Eligible(Firm f)=>Crew(f).Eligible;
        Firms("real", f=>f.Real);
        Firms("nominal", f=>f.Nominal);
        Firms("output", f=>f.Output);
        Firms("orders", f=>f.Orders);
        Firms("stock", f=>f.Stock);
        Firms("sales", f=>f.Sales);
        Firms("jobs", f=>f.Jobs);
        Firms("days", f=>f.JobDays);
        Firms("strikeDays", f=>f.K==6 ? book.Get($"Engine.strikeDays.{f.C}") : 0);
        Firms("strikePaid", f=>f.K==6 ? book.Get($"Homes.{f.C}.strikePaid") : 0);
        Firms("due", f=>f.Payroll);
        Firms("wages", f=>f.Wages);
        Firms("old", f=>f.OldWages);
        Firms("arrears", f=>f.Arrears);
        Firms("licensed", f=>f.Licensed);
        Firms("trainees", f=>f.Trainees);
        Firms("openingJobs", f=>Crew(f).OpeningJobs);
        Firms("eligible", Eligible);
        Firms("qualified", f=>Crew(f).Qualified);
        Firms("pending", f=>Crew(f).PendingRecognition);
        Firms("mentors", f=>Crew(f).Mentors);
        Firms("operators", f=>Crew(f).Operators);
        Firms("fitters", f=>Crew(f).Fitters);
        Firms("load", f=>Crew(f).Load, f=>f.MagicDays);
        Firms("mana", f=>Crew(f).WorkerMana*100, Eligible);
        Firms("focus", f=>Crew(f).WorkerFocus*100, Eligible);
        Firms("nextMana", f=>Crew(f).NextMana*100, Eligible);
        Firms("nextFocus", f=>Crew(f).NextFocus*100, Eligible);
        Firms("equipment", f=>f.Equipment, Eligible);
        Firms("locked", f=>Crew(f).Locked, Eligible);
        Firms("running", f=>Crew(f).DeviceWork, Eligible);
        Firms("calibration", f=>Crew(f).Calibration, Eligible);
        Firms("repaired", f=>Crew(f).Recalibrated, Eligible);
        Firms("stored", f=>Crew(f).Stored, Eligible);
        Firms("unfilled", f=>Crew(f).ToolsUnfilled);
        Firms("tools", f=>Crew(f).ToolsPaid);
        Firms("trainingPaid", f=>Crew(f).TrainingPaid);
        Firms("charge", f=>Crew(f).ChargePaid);
        Firms("magic", f=>f.MagicDays);
        Firms("fatigue", f=>f.Fatigue, Eligible);
        Firms("boost", f=>f.Boost, f=>f.MagicDays);
        Firms("cost", f=>f.ArcaneCost);
        Firms("request", f=>f.CreditNeed);
        Firms("limit", f=>book.Get($"Bank.limit.{f.C}.{f.K}"));
        Firms("quote", f=>book.Get($"Bank.quote.{f.C}.{f.K}")*100,f=>f.CreditNeed);
        Firms("payout", f=>f.Borrowed);
        Firms("loan", f=>f.Loan);
        Firms("interest", f=>f.Interest);
        Firms("principal", f=>f.Principal);
        Firms("firmCash", f=>book.Balance(f.Account));

        // 城际矩阵只计实付，不含城内周转，也不为两座城各算一次。
        var routes=new decimal[Cities*Cities];
        foreach(var move in book.Shipments)
            if(move.From!=move.To) routes[move.From*Cities+move.To]+=move.Paid;
        values.Add("routes",routes);
        Places("imports",t=>t.Imports);
        Places("exports",t=>t.Exports);
        Places("residents", t=>t.Residents);
        Places("idle", t=>t.Jobless);
        Places("movedIn", t=>t.MovedIn);
        Places("movedOut", t=>t.MovedOut);
        Places("consumption", t=>t.Consumption);
        Places("cashSpent", t=>t.CashSpent);
        Places("tradeDebt", t=>t.TradeDebt);
        Places("moneyGap", t=>t.MoneyGap);
        Places("stockGap", t=>t.StockGap);
        Places("homeCash", t=>book.Balance(Acct.Home(t.Id)));
        Places("deposit", t=>t.Deposit);
        Places("saved", t=>t.Saved);
        Places("withdrawn", t=>t.Withdrawn);
        Places("depositInterest", t=>t.DepositInterest);
        Places("localCash", t=>book.Balance(Acct.Local(t.Id)));
        Places("localDebt", t=>t.LocalDebt);
        Places("localLimit", t=>t.LocalLimit);
        Places("localRevenue", t=>t.Revenue);
        Places("remitted", t=>t.Remitted);
        Places("localBuy", t=>t.PublicBuy);
        Places("localAid", t=>t.AidPaid);
        Places("localBorrowed", t=>t.LocalBorrowed);
        Places("localInterest", t=>t.LocalInterest);
        Places("localPrincipal", t=>t.LocalPrincipal);
        var n = book.State;
        Total("bankIn",book.Payments.Where(p=>p.To==Acct.Bank).Sum(p=>p.Amount));
        Total("bankOut",book.Payments.Where(p=>p.From==Acct.Bank).Sum(p=>p.Amount));
        Total("treasuryIn",book.Payments.Where(p=>p.To==Acct.Central).Sum(p=>p.Amount));
        Total("treasuryOut",book.Payments.Where(p=>p.From==Acct.Central).Sum(p=>p.Amount));
        Total("operations",n.BankOperations);
        Total("reserve",book.Get("Bank.reserve"));
        Total("waiting",book.Get("Bank.waiting"));
        Total("bankCash",book.Balance(Acct.Bank));
        Total("rate",n.Rate*100);
        Total("governmentLoans",n.PublicDebt + values["localDebt"][0]);
        Total("assets",values["bankCash"][0] + values["loan"][0] + values["governmentLoans"][0]);
        Total("loss",n.BankLoss);
        Total("overdue",book.Get("Bank.overdue"));
        Total("defaults",n.Defaults);
        Total("saverDue",book.Get("Bank.interestOwed"));
        Total("capital",book.Get("Bank.capital"));
        Total("treasury",book.Balance(Acct.Central));
        var restricted=book.Get("Fiscal.C.Restricted");
        Total("restricted",restricted);
        Total("otherCash",book.Balance(Acct.Central)-restricted);
        Total("publicDebt",n.PublicDebt);
        Total("publicLimit",n.PublicLimit);
        Total("revenue",n.Revenue);
        Total("external",n.ExternalRevenue);
        Total("buy",n.PublicBuy);
        Total("aid",n.AidPaid);
        Total("centralAid",book.Payments.Where(p=>p.From==Acct.Central && p.To.StartsWith("h.",StringComparison.Ordinal)).Sum(p=>p.Amount));
        Total("townAid",n.AidPaid-values["centralAid"][0]);
        Total("borrowed",n.Borrowed);
        Total("borrowNeed",n.BorrowNeed);
        Total("principalPaid",n.Principal);
        Total("interestPaid",n.Interest);
        return new(book.Month,values);
    }
}
