using System.Globalization;
using static Nolan.Core.Winter.Politics.WinterPoliticsData;

namespace Nolan.Core.Winter.Politics;

public sealed record CabinetInput(int Day, bool Decree, bool WorksFirst, bool OversightFirst, bool Delegated,
    int OtherCosts, string Tax, string Agenda, string Deal, bool Persuaded, string Tie, string Assent,
    bool Emergency, bool Managed, string ReviewTie = "", string ReviewAssent = "",
    bool TaxPaired = true, bool TaxApproved = true, int MinuteOfDay = 0, int TaxRevision = 0);

public sealed record CabinetView(bool Authorized, bool Works, bool Bank, bool Academy, bool Golden, bool Inspector,
    decimal Points, decimal Prestige, int Stress, string First, string Second, int AgendaLeft, int Yes, int No,
    int Abstain, string Vote, bool Funded, bool TaxEffective, bool PromiseKept, string Spirit)
{
    public string TaxStage { get; init; } = "";
    public bool TaxEligible { get; init; }
    // 预算送审时即可查阅配套版本。年度预算尚未通过时，TaxEligible 仍为假。
    public TaxReference? PairedTax { get; init; }
    public string PromiseInfo { get; init; } = "";
    public string PenaltyInfo { get; init; } = "";
    public decimal TalkPrice { get; init; }
    public decimal SpentOnTalk { get; init; }
    // 危机临时槽与冻结的原任务并列可查。原任务保留半分钟精度，不用显示名称反查进度。
    public FocusWork? FrozenFirst { get; init; }
    public FocusWork? FrozenSecond { get; init; }
    internal CabinetJournal Journal { get; init; } = CabinetJournal.Empty;
    public CabinetRoll[] Ballots => Journal.Read(PairedTax);
}

/// <summary>
/// 从已发生的玩家决定投影到当日指定分钟，默认零时。尚未收到的选择保持等待。
/// OtherCosts 只含已付的外部政治点，临时会议和游说由本模块计费。游说结果由外层传入。
/// </summary>
public static partial class WinterCabinet
{
    public static CabinetView Evaluate(CabinetInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentOutOfRangeException.ThrowIfNegative(input.Day);
        ArgumentOutOfRangeException.ThrowIfNegative(input.OtherCosts);
        if (input.TaxRevision is < 0 or > 15)
            throw new ArgumentOutOfRangeException(nameof(input.TaxRevision));
        if (input.MinuteOfDay is < 0 or >= 1440)
            throw new ArgumentOutOfRangeException(nameof(input.MinuteOfDay));
        var today = Epoch.AddDays(input.Day);
        var plan = Policies(input, today);
        var (book, afterCosts, left) = Parliament(input, today, plan, out decimal talkSpent);
        if (book.Today < today)
            book = book.Advance(today);
        var pending = book.Bills.GetValueOrDefault(Relief);
        var promise = ReviewPledge(input, pending, today);
        var ballot = pending?.Record.LastOrDefault()?.Division;
        string verdict = pending?.Stage switch
        {
            ActStage.Tie => "tie",
            ActStage.Assent => "passed",
            ActStage.Defeated => "rejected",
            ActStage.Returned => "returned",
            ActStage.Scheduled when pending.Returns.Length != 0 => "returned",
            ActStage.Enacted => "signed",
            _ => "pending"
        };
        bool signed = pending?.Applies(today) == true;
        bool eligible = book.TaxReady(Tax, Budget, TaxText(input));
        bool taxEffective = eligible && book.Bills[Tax].Applies(today) && book.Bills[Budget].Applies(today);
        bool golden = plan.Completed.ContainsKey(PolicyIds.Prosperity);
        return new(plan.Authorized, Done(PolicyIds.Works), Done(PolicyIds.Bank), Done(PolicyIds.Academy),
            golden, Done(PolicyIds.Inspector), afterCosts.Spend(input.OtherCosts).Points, book.Prestige, plan.Stress,
            Describe(plan.RunningFirst), !plan.Authorized ? "尚未授权" : plan.ActiveCrisis != null ? "暂停" :
                Describe(plan.RunningSecond), left, ballot?.Yes ?? 0, ballot?.No ?? 0, ballot?.Abstain ?? 0,
            verdict, signed, taxEffective, promise.Kept,
            golden ? "黄金年代" : plan.Authorized ? "敕令施行" : "政务积压")
        {
            TaxEligible = eligible, TaxStage = TaxProgress(input, book, today, eligible, taxEffective),
            PairedTax = book.Bills.GetValueOrDefault(Budget)?.PairedTax,
            TalkPrice = book.PriceOfTalk(TalkBase), SpentOnTalk = talkSpent,
            FrozenFirst = plan.ActiveCrisis == null ? null : plan.Primary,
            FrozenSecond = plan.ActiveCrisis == null ? null : plan.Secondary,
            PenaltyInfo = StandingCharges(book), PromiseInfo = promise.Notice,
            Journal = CabinetJournal.Record(book.Bills.Values)
        };

        bool Done(string key) => plan.Completed.ContainsKey(key);
    }

    // 稿号取自已提交的四项修订组合。同稿重读和不同的修改顺序会得到同一编号。
    private static string TaxText(CabinetInput input) =>
        input.TaxRevision == 0 || input.Tax is not ("a" or "b") ? input.Tax :
            FormattableString.Invariant($"{input.Tax}-{input.TaxRevision:00}");

    private static string TaxProgress(CabinetInput input, Legislature book, DateOnly today, bool eligible, bool effective)
    {
        if (!input.Decree || today < new DateOnly(Epoch.Year, 10, 1))
            return "税改尚未列入议程。";
        if (input.Tax == "old")
            return "沿用旧法，仍按整档核定。";
        if (!book.Bills.TryGetValue(Tax, out var proposal))
            return "等待选择税案，现行核定沿用旧法。";
        string name = CabinetJournal.TaxLabel(proposal.TextVersion);
        if (proposal.Stage == ActStage.Scheduled)
            return $"{name}预留 2 点议程，10 月 10 日核件。";
        if (proposal.Stage == ActStage.NeedsDocuments)
            return $"{name}缺配套，送回补件，未表决。沿用旧法。";
        var votes = proposal.Record[^1].Division;
        string count = $"{name} {votes.Yes} 票赞成、{votes.No} 票反对，";
        if (proposal.Stage == ActStage.Defeated)
            return count + "议会否决。沿用旧法。";
        if (!eligible)
            return count + "已颁布，等待配套年度预算。";
        if (!effective)
            return $"{name}和配套年度预算均已通过，待次年生效。";
        return $"{name}已生效，可用于本年首次核定。旧通知金额不变。";
    }

    private const decimal TalkBase = 3m;

    private static string StandingCharges(Legislature book)
    {
        if (book.ActivePenalties.IsEmpty)
            return $"当前无退回加价。游说原价 {TalkBase} 点。";
        var fees = book.Bills.Values.Where(a => !a.Returns.IsEmpty)
            .Select(a => (Name: a.Id == Previous ? "邮运案" : "冬赈案", End: a.Returns[^1].AddDays(ReturnPrices.DurationDays)))
            .Where(e => e.End > book.Today).OrderBy(e => e.End)
            .Select(e => FormattableString.Invariant($"{e.Name} {e.End:yyyy/M/d} 到期"));
        var price = book.PriceOfTalk(TalkBase);
        return FormattableString.Invariant($"{string.Join("、", fees)}。交涉费只取最高 +{(price / TalkBase - 1) * 100:0.##}%，游说 {TalkBase} → {price:0.##} 点。");
    }

    private static (bool Kept, string Notice) ReviewPledge(CabinetInput input, Act? act, DateOnly date)
    {
        var accepted = new DateOnly(Epoch.Year, 11, 5);
        if (date < accepted || act == null || input.Deal is not ("" or "open"))
            return (false, "");
        var terms = ReviewPromise;
        string notice = FormattableString.Invariant($"第 22 席 · {terms.Deadline:yyyy/M/d} 前{terms.Text}，逾期{terms.Consequences}。");
        if (input.Deal == "")
            return (false, notice + "签署即交。即使议案被否，约定仍在。");
        var promises = new PoliticalPromises().Accept(ReviewPromise, accepted).Observe(act);
        // 切片剧本在正式签署时另行提交复核令。送出指令和复核办结并非同一份证据。
        if (act.Signed is { } signed && signed <= date)
            promises = promises.RecordExecution(Relief, PromiseTarget.IssueReview, signed);
        var entry = promises.CloseDay(date).Items[terms.Id];
        string state = entry.Status switch
        {
            PromiseStatus.Kept => FormattableString.Invariant($"{entry.Decided:M/d} 已提交，补发另查。"),
            PromiseStatus.Broken => "到期未交，已记失约。",
            _ when !promises.DueSoon(date).IsEmpty => "一周内到期，尚待提交。",
            _ when act.Stage == ActStage.Defeated => "议案虽被否决，承诺仍待履行。",
            _ => "待提交，签署时一并办理。"
        };
        return (entry.Status == PromiseStatus.Kept, notice + state);
    }

    private static string Describe(FocusWork? work) => work == null ? "空闲" :
        string.Create(CultureInfo.InvariantCulture,
            $"{work.Focus.Name} {decimal.Truncate(work.CompletedDays * 10m) / 10m:0.#}/{work.Focus.WorkMinutes / PolicyProgram.Day} 日");

    private static PolicyProgram Policies(CabinetInput input, DateOnly date)
    {
        var plan = new PolicyProgram(Rates);
        if (input.Decree)
        {
            plan = plan.Start(Mandate);
            if (At(1, 8))
                plan = input.WorksFirst ? plan.Start(Works).Start(Bank) : plan.Start(Bank).Start(Works);
            if (At(2, 16))
                plan = plan.Start(Prosperity);
            if (At(3, 1))
                plan = input.OversightFirst ? plan.Start(Inspector).Start(Academy) : plan.Start(Academy);
            if (At(9, 1))
            {
                plan = plan.Start(Shipping).Start(Storage);
                if (input.Delegated)
                    plan = plan.Delegate("expand-granary", true);
            }
            if (input.Emergency && At(10, 1))
                plan = plan.TakeOver(Coal, Urgency.EssentialSupply);
        }
        return plan.AdvanceTo(input.Day * PolicyProgram.Day + input.MinuteOfDay);

        bool At(int month, int day)
        {
            var when = new DateOnly(Epoch.Year, month, day);
            if (date < when)
                return false;
            plan = plan.AdvanceTo((when.DayNumber - Epoch.DayNumber) * PolicyProgram.Day);
            return true;
        }
    }

    private static (Legislature Book, PolicyProgram Plan, int Left) Parliament(CabinetInput input, DateOnly today,
        PolicyProgram plan, out decimal talkSpent)
    {
        talkSpent = 0m;
        var october = new DateOnly(Epoch.Year, 10, 1);
        var november = october.AddMonths(1);
        var december = november.AddMonths(1);
        var fiscalStart = december.AddMonths(1);
        const decimal basePrestige = 100m;
        if (!input.Decree || today < october)
            return (new(Opening, Epoch, basePrestige, ReturnPrices), plan, 5);

        // 十月退回邮运账目公开案，十一月该案自动优先，占 1 点议程。
        var book = new Legislature(Opening, october, basePrestige, ReturnPrices)
            .File(Previous, "postal-1", Motion.Ordinary).OpenRegular().Schedule(Previous);
        book = Routine(Previous).Assent(Previous, sendBack: true);
        if (input.Tax is "a" or "b")
        {
            book = book.File(Tax, TaxText(input), Motion.Tax).Schedule(Tax);
            var inspection = october.AddDays(9);
            if (today < inspection)
                return (book, plan, book.Session!.Left);
            book = book.Advance(inspection);
            if (!input.TaxPaired)
                book = book.ReturnIncompleteTax(Tax);
            else
            {
                // 送审选择改变合成票向，仍按在任名册逐人表决。
                book = book.Vote(Tax, book.House.Deputies.Keys, input.TaxApproved ? RoutineVotes : BaseVotes);
                if (book.Bills[Tax].Stage == ActStage.Assent)
                    book = book.Assent(Tax, effective: fiscalStart);
            }
        }
        if (today < november)
            return (book, plan, book.Session!.Left);

        book = book.Advance(november).OpenRegular();
        book = Routine(Previous).Assent(Previous);
        if (input.Agenda.Length == 0)
            return (book, plan, book.Session!.Left);
        if (input.Agenda is not ("relief" or "budget" or "extra"))
            throw new ArgumentException("Unknown agenda.", nameof(input));
        book = book.File(Budget, input.Managed ? "managed-1029" : "proposed-1029", Motion.AnnualBudget)
            .File(Relief, "register", Motion.Supplement);
        if (book.Bills.GetValueOrDefault(Tax)?.Stage == ActStage.Enacted)
            book = book.PairTaxBudget(Budget, Tax);
        if (input.Agenda == "relief")
            book = book.Schedule(Relief);
        else
            PassBudget();
        int remaining = book.Session!.Left;
        if (input.Agenda == "extra")
        {
            (book, plan) = book.OpenExtra(plan, SpecialCost, SpecialSize);
            book = book.Schedule(Relief);
        }

        var negotiation = november.AddDays(4);
        if (today < negotiation || input.Deal.Length == 0)
            return (book, plan, remaining);
        book = book.Advance(negotiation);
        if (input.Deal == "talk")
        {
            // 受理日即按当时生效的最高修正付费。结果成败、次月审理或重审均不改变这笔收据。
            talkSpent = book.PriceOfTalk(TalkBase);
            plan = plan.Spend(talkSpent);
        }
        if (input.Deal == "open")
            book = book.Edit(Relief, "register-review");
        if (input.Deal is "open" or "favor" || input.Deal == "talk" && input.Persuaded)
            book = book.WithChamber(book.House.Confirm(Relief, Swing));

        bool deferred = input.Agenda == "budget";
        if (deferred && today >= december)
        {
            book = book.Advance(december).OpenRegular().Schedule(Relief);
            remaining = book.Session!.Left;
        }
        DateOnly hearing = (deferred ? december : november).AddDays(9);
        if (today < hearing)
            return (book, plan, remaining);
        Decide(hearing, input.Tie, input.Assent);
        if (book.Bills[Relief].Stage is ActStage.Tie or ActStage.Assent || today < december)
            return (book, plan, remaining);

        // 退回案的保证票跨月保留，皇帝的决胜与签署每轮另等选择。
        // 尾参单值只用于第一轮重审。跨年演练可按轮次用逗号保留后续决定。
        var nextMonth = deferred ? fiscalStart : december;
        var directions = input.ReviewTie.Split(',');
        var signatures = input.ReviewAssent.Split(',');
        for (int round = 0; nextMonth <= today; round++, nextMonth = nextMonth.AddMonths(1))
        {
            book = book.Advance(nextMonth).OpenRegular();
            if (nextMonth == december && input.Agenda == "relief")
                PassBudget();
            remaining = book.Session!.Left;
            var review = nextMonth.AddDays(4);
            if (book.Bills[Relief] is not { Stage: ActStage.Scheduled, Returns.Length: > 0 } || today < review)
                break;
            Decide(review, directions.ElementAtOrDefault(round), signatures.ElementAtOrDefault(round));
            if (book.Bills[Relief].Stage != ActStage.Returned)
                break;
        }
        if (book.Today.Year != today.Year || book.Today.Month != today.Month)
            remaining = 5;
        return (book.Advance(today), plan, remaining);

        Legislature Routine(string id) => book.Vote(id, book.House.Deputies.Keys, RoutineVotes);

        void PassBudget()
        {
            book = book.Schedule(Budget);
            book = Routine(Budget).Assent(Budget, effective: fiscalStart);
        }

        void Decide(DateOnly date, string? direction, string? signature)
        {
            book = book.Advance(date).Vote(Relief, book.House.Deputies.Keys, BaseVotes);
            if (book.Bills[Relief].Stage == ActStage.Tie && direction is "yes" or "no")
                book = book.BreakTie(Relief, direction == "yes");
            if (book.Bills[Relief].Stage == ActStage.Assent &&
                (signature is "sign" or "return" || !book.HasStanding(book.NextReturnCost(Relief))))
                book = book.Assent(Relief, signature == "return");
        }
    }
}
