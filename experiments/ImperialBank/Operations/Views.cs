using Nolan.Core.Finance;
using Nolan.Core.Winter.Economy;
using Nolan.Macro;
using static Nolan.Core.Winter.Economy.Settlement;

namespace BankOperations;

internal static class Views
{
    private static object Overview(State state, EconomyMonth? detail, bool managed)
    {
        decimal? turnover = detail==null ? null : detail.Credit?.Balance ?? Lending.Demand;
        return new
        {
            state.Month,state.Real,state.Nominal,state.Cost,state.Work,state.Gap,state.FreeCash,
            state.Received,state.Spending,state.Treasury.Principal,state.Treasury.Payable,state.UnservedTons,
            state.Interest,state.Restricted,state.Treasury.Budget,state.Treasury.Limit,state.Treasury.Credit,
            wage=state.Cities.Sum(x=>x.SectorPay), missed=state.Cities.Sum(x=>x.MissingGoods),
            lost=detail?.LostDays, progress=managed ? null : detail?.World.WorkRisk.Phase.ToString(),
            fill=detail?.Credit?.Fill, rate=detail?.Active.Rate, turnover,
            notes=detail?.Banks.Office.Outstanding, disbursed=state.Relief.Claimed,
            rateOffered=detail?.Credit?.NewRate,oldInterest=detail?.Credit?.OldInterest,
            contractPay=state.At("铎林").Sectors.Single(x=>x.Branch==Industry.Machinery).TemporaryPay,
            contracted=detail?.Credit?.Approved, receipt=detail?.Fiscal?.Borrowed, overdue=detail?.Fiscal?.Overdue,
            hours=state.At("铎林").TempDays, elm=state.At("白榆").SectorPay,
            sectors=state.Cities.SelectMany(x=>x.Sectors).GroupBy(x=>(int)x.Branch<=3 ? 0 : (int)x.Branch<=9 ? 1 : 2)
                .OrderBy(x=>x.Key).Select(x=>x.Sum(s=>s.Value))
        };
    }

    internal static object View(Run game)
    {
        if (!game.Active) return new { active=false };
        var recent=game.Current;
        bool managed=game.Mode==FinanceMode.Managed, full=game.Mode==FinanceMode.Manual;
        var close=game.Month;
        var world=recent.World;
        var stats=EconomyMonth.History.Value.Take(11).Select(x=>Overview(x,null,managed))
            .Concat(game.Months.Select(x=>Overview(x.World,x,managed))).ToArray();
        var cells=full && !game.Finished ? Enum.GetValues<Instrument>().Select(k=>new
        {
            instrument=k, due=Mandates.Start(k,close), available=Mandates.Start(k,close)<=72
        }).ToArray() : null;
        var bank=recent.Banks;
        var updated=game.Orders.Current;
        string? warning=null;
        if (!managed)
        {
            if (game.Mode==FinanceMode.Guided && game.Pending!=Petition.None) warning="一项决定正在等待答复，请回到国家治理查看。";
            else if (recent.Fiscal?.Overdue>0) warning="有到期本金未清偿。旧券继续列账，查到期清册。";
            else if (recent.World.Treasury.Payable>0) warning="已到期的支出仍有欠付。先保法定义务，扩建暂缓。";
            else if (recent.World.WorkRisk.Phase==EmergencyPhase.National)
                warning="全国工日严重受损。先查周转贷款和准备金限制，连续两月恢复才解除紧急状态。";
            else if (recent.LostDays>.045m || recent.Credit?.Fill<.9m)
                warning="下期排班承压。工场周转不足，已出现缩班。";
            else if (recent.World.UnservedTons>0) warning="部分地区仍缺粮。调粮受限于现有余粮，补助只解现金之急。";
            else if (game.DueSoon>world.FreeCash && game.DueSoon>0)
                warning="未来三个月到期的本金超过可用现款。已准备续借，成交通知尚未收到。";
        }
        var reserveUsed=close%12==0 ? 0 : recent.Treasury.TransferUsed;
        return new
        {
            active=true, month=close,mode=game.Mode,game.Horizon,game.Finished,game.MandatoryDone,
            pending=game.Pending.ToString(), game.DueSoon, warning, history=stats, cells,
            draft=full ? game.Draft.ToArray():null, queue=full ? game.Orders.Queue.ToArray():null,
            current=recent.Active, administered=updated, next=full ? game.Orders.ActiveAt(close+1).WithinBudget():null,
            votes=game.Votes, approvals=game.Advice.Choices,
            activeTools=full ? new
            {
                annualClose=Mandates.Start(Instrument.Year,close)-3, reserveUsed, nextCap=game.Orders.ActiveAt(close+1).Year,
                transferAllowed=world.Treasury.Payable == 0 && world.WorkRisk.Phase!=EmergencyPhase.National ?
                    Math.Min(5-reserveUsed,(int)Math.Floor(world.FreeCash/Treasury.TransferAmount(1))) : 0,
                noteLaw=Mandates.NoteLaw,due=world.Debt.Series.Min(x=>x.DueMonth),
                scheduled=world.Debt.Series.OrderBy(x=>x.DueMonth).First().Principal,
                bank.Office.Reserves,bank.Office.Outstanding,bank.Office.ConvertibleRoom,bank.Bank.Cash,
                bank.Bank.Deposits,bank.Bank.Capital,bank.Bank.RiskAssets,bank.Bank.Impairment,
                loans=bank.Working,report=recent.Credit,treasury=recent.Fiscal,
                past=game.Months.SelectMany(x=>x.Effective.Select(y=>new{ y.Request,y.Filed,y.Due })).ToArray()
            } : null
        };
    }

    public static object Book(Run game,int month)
    {
        if (!game.Active || month<12 || month>game.Month) throw new InvalidOperationException("此期报告尚不可查阅。");
        var sheet=game.Months[month-12];
        var s=sheet.World;
        var account=sheet.Banks;
        var local=s.Cities.Select(city=>new
        {
            city.Name,city.Jobs,city.Real,city.WorkingDays,city.Cost,city.SectorPay,city.Unmet,city.Retail,
            city.TaxesPaid,city.NewTaxes,city.MissingGoods,city.ShortOfCash,city.TaxDue,city.Purse.Cash,
            city.Purse.Principal,city.Purse.Payable,foodLossPercent=city.Unserved(),
            sectors=city.Sectors.Select(branch=>new
            {
                branch.Branch, branch.Jobs, branch.Days,branch.Payroll,branch.TemporaryPay,branch.Value,
                branch.Orders,branch.Delivered,branch.Revenue
            })
        }).ToArray();
        return new
        {
            month,active=sheet.Active,sheet.Fiscal,
            credit=sheet.Credit, paper=account.Lines, deposits=account.Bank.Deposits, account.Bank.Cash,
            account.Bank.Capital,account.Bank.Bonds,account.Bank.Loans,account.Bank.Impairment,account.Bank.OfficialLoan,
            account.Office.Reserves,account.Office.Outstanding,
            issued=s.Debt.Series.OrderBy(x=>x.DueMonth).Select(x=>new
            {
                x.Id,x.Principal,x.Starts,x.DueMonth,x.AnnualRate,bankHolds=x.Holdings[0]
            }),
            effective=game.Mode==FinanceMode.Managed ? null : sheet.Effective.ToArray(),local
        };
    }
    private static decimal Unserved(this City town) => Post(town.FoodLoss*100);
}
