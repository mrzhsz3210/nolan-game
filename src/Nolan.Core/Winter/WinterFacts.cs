using Nolan.Core.Winter.Office;
using Nolan.Core.Winter.Economy;
using Nolan.Core.Winter.Politics;
using Nolan.Core.Operations;
using Nolan.Core.Decisions;
using Nolan.Core.Finance;
using static Nolan.Core.Winter.WinterTime;

namespace Nolan.Core.Winter;

/// <summary>
/// 角色在当前时点以前的已决事实。按同一个稳定的事项编号引用一次性操作，
/// 从来不把历次查询算出的余额叠加。只能通过 WinterSession 的角色查询出示给玩家。
/// </summary>
internal sealed class WinterFacts
{
    private readonly Dictionary<string, Answer> _orders;
    internal readonly Chapter Part;
    internal readonly WinterSave World;
    internal readonly WinterPack Pack;
    internal readonly MarketView Market;
    internal readonly MarketInput Trade;
    internal readonly CabinetView Crown;
    internal readonly CabinetInput Agenda;
    internal readonly FranchiseView Franchise;
    internal readonly OfficeView Office;
    internal readonly TaxBookView? Tax;
    internal readonly YardResult Yard;
    internal readonly PaymentView Payments;
    internal readonly CourierView Courier;
    internal readonly string Mode;
    internal int Revision => _orders.GetValueOrDefault("tax")?.Revision ?? Part.DraftRevision;
    internal readonly int FundDay;
    internal readonly int Today;
    internal string this[string id] => _orders.GetValueOrDefault(id)?.Choice ?? "";
    internal bool Has(string id) => _orders.ContainsKey(id);
    internal bool Is(string id, string option) => this[id] == option;
    internal bool AtLeast(int md) => Today >= Days(md);
    internal bool InHand(string id) => Part.Knows(id);
    internal bool Working => this["yard"] is "deputy" or "self";
    internal string Roll => this["shift"];
    internal bool Favor => Is("deal", "favor");
    internal bool Workers => Is("release", "sign");
    internal bool Client => Is("file", "submit");
    internal bool Checked => Is("visit", "ledger");
    internal bool Crisis => Is("coal","wait") && !Is("study","heat");
    internal string Tie => Has("vote2") ? this["vote2"] : this["vote"];
    internal string Seal => Has("seal2") ? this["seal2"] : this["seal"];
    internal int Exposure => Math.Max(0, 1 + (Is("visit","mill") ? 1 : 0) + (Is("print","issue") ? 2 : 0)
        + (Is("network","meeting") ? 2 : 0) - (Is("release","quiet") ? 1 : 0));
    internal int Contacts => 2 + (Checked ? 8 : Is("visit","mill") ? 15 : 0)
        + (Is("network","meeting") ? 10 : Is("network","pairs") ? 4 : 0);
    internal int Copies => Is("print","issue") ? 320 : Is("print","circle") ? 60 : 0;
    internal decimal PressFund => 22m - Copies * .025m - (Is("network","meeting") ? 5 : Has("network") ? 1 : 0);
    internal decimal Personal => 18m - (Is("shop","skirt") ? 12 : Is("records","needle") ? 2 : 0)
        - (Is("treat","pastry") ? Math.Round(Market.Food / 3, 2) : 0) - (Is("freeHour","lesson") ? 5 : 0);
    internal bool Tea => Is("invitation","yes");
    internal bool Together => Is("afternoon","walk") && Is("return","door");
    internal bool Signed => Crown.Funded;

    public WinterFacts(WinterPack pack, WinterSave world, Chapter part, bool closingMonth = false)
    {
        (Pack, World, Part, Today) = (pack, world, part, part.Minute / Day);
        var prior = world.Finished.Where(c => c.Role != part.Role).ToArray();
        _orders = prior.SelectMany(c => c.Orders).Concat(part.Orders)
            .Where(o => o.At <= part.Minute).ToDictionary(o => o.Scene);
        Mode = this["downgrade"] is "assisted" or "auto" ? this["downgrade"] : Has("earlyBank") ? this["earlyBank"] : this["bank"];
        int costs = (Working ? 25 : 0) + (Is("coal", "import") ? 8 : Is("coal","rail") ? 4 : 0)
            + (Is("taxSupport","joint") ? 6 : 0);
        bool persuaded = _orders.GetValueOrDefault("deal")?.Won == true;
        Agenda = new CabinetInput(Today, Has("decree"), !Is("priority","bank"),
            Is("reform","watch"), Is("yard","deputy"), costs, this["tax"], this["agenda"], this["deal"],
            persuaded, Tie, Seal, Crisis, Mode == "auto", this["reviewVote"], this["reviewSeal"],
            !Is("taxSupport","pause"), Is("taxSupport","joint"),part.Minute%Day,TaxRevision:Has("tax")?Revision:0);
        Crown = WinterCabinet.Evaluate(Agenda);
        // 议员当面送达提议时才开启分支。月初的资料不能写入次日剧情。
        int invitation=At(305,9);
        Franchise=WinterCabinet.Franchise(part.Minute<invitation?Math.Min(Days(305)-1,Today):Today,this["franchise"]);
        if(!Has("priority") && Crown.Authorized || Crown.Golden && !Has("reform"))
            Crown=Crown with {First="等待安排",Second="等待安排"};
        if(Date(part.Minute).Month==4)Crown=Crown with {AgendaLeft=Franchise.AgendaLeft};
        Trade = new MarketInput(Today, Mode, this["study"], Working, this["route"],
            Roll, Is("credit","yes"), this["coal"], this["tax"], Crown.TaxEffective, DayMinute:closingMonth?Day:part.Minute%Day);
        Market = WinterMarket.Evaluate(Trade);
        if (Has("tax"))
        {
            Tax = WinterMarket.TaxBook(this["tax"],Crown.TaxEligible,Crown.TaxEffective,Revision);
            Market = Tax.Project(Market);
        }
        else if (part is { Role:Role.Oswin, Pending:"tax" } && part.Minute>=At(1001,10))
        {
            // 拟稿只改变预计值。未送审前不写 Tax，也不能提前扣配套预算或更改本年核定。
            Market=WinterMarket.TaxBook(part.DraftPlan,false,false,part.DraftRevision).Project(Market);
        }
        // 当期交易与通知仍以月末最后一分钟为界。持续作业在关账时算足最后一日。
        int through = closingMonth ? Today + 1 : Today;
        bool late = Is("agenda","budget");
        FundDay = !Signed ? -1 : Days(Seal == "return" ? late ? 10105 : 1205 : late ? 1210 : 1110);
        Courier = WinterDispatch.Project(part.Minute,this["courier"],this["petition"],this["travel"],this["copies"],
            Crown.Authorized,false);
        Payments=WinterMarket.Payments(new PaymentInput(Today,Working,Market.ResearchCost,this["coal"],FundDay,
            Courier.Travel,this["budgetPlan"],this["interest"],Mode,
            Cleared:Has("plan") && Today>=Days(1211), BudgetApproved:Has("agenda") && (!Is("agenda","relief") || AtLeast(1201)),
            DayMinute:closingMonth?Day:part.Minute%Day,
            ReliefThousands:part.Role==Role.Oswin?part.ReliefThousands:prior.FirstOrDefault(x=>x.Role==Role.Oswin)?.ReliefThousands??10));
        if(Payments.Fare>0)
            Courier = WinterDispatch.Project(part.Minute,this["courier"],this["petition"],this["travel"],this["copies"],
                Crown.Authorized,true);
        // 已经签收的补发结果不会被后来篇章的取证加速再次改写。
        var filed = part.Role == Role.Ilena && part.FinalTitle.Length != 0 ? part :
            prior.FirstOrDefault(c => c.Role == Role.Ilena);
        var worker = filed is null ? Workers : filed.Knows("_workers") && AtLeast(1212);
        var petition = filed is null ? Client : filed.Knows("_petition") && AtLeast(1217);
        var emperor = part.Role == Role.Oswin ? part : prior.SingleOrDefault(x => x.Role == Role.Oswin);
        Yard = YardResult.Project(pack, part.Minute, Working, this["route"], emperor?.YardRoll ?? world.Seed);
        Office = WinterOffice.Evaluate(new OfficeInput(through, Crown.Authorized, Crown.Inspector, Market.AuditBoost,
            Is("yard","deputy"), FundDay, Market.ArrivalDay, world.Origin switch { 0 => "address", 1 => "neglect", _ => "erase" },
            this["plan"], Is("expedite","yes"), this["probe"], this["response"], petition, worker, Favor, closingMonth ? 0 : part.Minute % Day,
            Payments.Transfer,Courier.Clerks,worker && Is("testimony","ask") && world.Origin==2,Yard.Complete));
    }

    public bool Applies(string id) => id switch
    {
        "earlyBank" => Is("priority","bank"),
        "bank" => !Has("earlyBank"),
        "budgetPlan" => Mode is "assisted" or "full",
        "interest" => Mode == "full",
        "route" => Working && Yard.Wait,
        "downgrade" => Mode is "full" or "assisted",
        "shift" => Working,
        "taxSupport" or "taxVote" => this["tax"] is "a" or "b",
        "panic" => Market.Emergency,
        "vote" => !Is("agenda","budget") && Crown.Vote == "tie",
        "reviewVote" => Is("seal","return") && Crown.Vote == "tie",
        "reviewSeal" => Is("seal","return") && Crown.Vote == "passed",
        "vote2" => Is("agenda","budget") && Crown.Vote == "tie",
        "seal" => !Is("agenda","budget") && Crown.Vote == "passed",
        "seal2" => Is("agenda","budget") && Crown.Vote == "passed",
        "copies" => Courier.Paid!=null,
        "testimony" => Checked,
        "refer" => Is("response","refer") && Crown.Inspector,
        "proof" or "consent" => Is("retainer","signed"),
        "directory" or "directions" => Is("retainer","oral"),
        "file" => Is("retainer","signed") && Is("consent","private"),
        "alternate" => !Is("retainer","signed") || !Is("consent","private"),
        "shop" => Is("errand","tailor"),
        "records" => Is("errand","records"),
        _ => true
    };

    public string Block(string key, string option)
    {
        if (key == "downgrade" && option != "keep")
        {
            var current = Mode == "full" ? FinanceMode.Manual : FinanceMode.Guided;
            var aim = option == "assisted" ? FinanceMode.Guided : FinanceMode.Managed;
            if (aim == current) return "当前已由顾问协办。";
            if (aim > current) return "本历史内不能调高金融参与程度。";
            _ = FinanceParticipation.Unopened.Select(current).Select(aim);
        }
        if(key=="budgetPlan" && option=="divide" && Mode!="full")return "宏观调控只定大类，逐项分配须全面管理。";
        if (key == "yard" && option != "skip" && (!Crown.Works || Crown.Points < 25 || !Yard.CanStart))
            return "尚缺经费、政治点或工务部批准。";
        if (key == "route" && !Yard.Wait) return "已经处理这份调度请求。";
        if (key == "travel" && option!="skip")
        {
            if(!Courier.CanOrder)return "无有效批复，仍须依原件办理。";
            if(option=="loan" && Mode=="auto")return "由帝国银行自动核对新增授信。";
        }
        if (key == "plan" && !Office.Chair) return "敕令尚未生效。";
        if (key == "release" && option == "sign" && !Checked) return "没有取得经本人核准的具名证词。";
        if (key == "consent" && option == "private" && !Is("retainer","signed")) return "当事人只要口头指路。";
        if (key == "shop" && option == "skirt" && Personal < 12) return "手头的钱不够。";
        if (key == "treat" && option == "pastry" && Personal < Math.Round(Market.Food/3,2))
            return "纸封里不够付这份点心。";
        if (key == "freeHour" && option == "lesson" && Personal < 5) return "纸封里不足五洛朗，家用不能拿来付学费。";
        if (key == "afternoon" && option == "walk" && Tea) return "已约好与妹妹一起出门。";
        return "";
    }
}

internal sealed record YardResult(bool CanStart, bool Wait, bool Complete, decimal Balance, decimal Debt,
    decimal Local, decimal Throughput, decimal Freight, DecisionBlock Block)
{
    private static readonly DecisionKey Works = new("expand-granary","white-elm");
    internal static YardResult Project(WinterPack pack, int minute, bool start, string route, ulong draw)
    {
        var work = new OperationSession(pack.Works, draw);
        var check = work.Query(Works)!.Block;
        static void Guard(DecisionBlock x)
        {
            if (x != DecisionBlock.None) throw new InvalidOperationException($"仓场指令未完成 {x}。");
        }
        if (start)
        {
            Guard(work.Start(Works,"request-A"));
            long elapsed = Math.Max(0,minute - At(901));
            Guard(work.AdvanceTo(elapsed));
            if (route != "")
            {
                var q = work.Pending ?? throw new InvalidDataException("缺少待答的调度请求。");
                Guard(work.Answer(q.InstanceId,q.StageId,route));
                Guard(work.AdvanceTo(elapsed));
            }
        }
        var freight = work.Account("freight")!;
        return new(check == DecisionBlock.None, work.Pending != null, start && work.Query(Works)!.Active == null,
            work.Account("treasury")!.Balance, work.Account("principal")!.Balance,
            work.Account("white-elm-funds")!.Balance, freight.Growth?.Value ?? 0, freight.Balance, work.Query(Works)!.Block);
    }
}
