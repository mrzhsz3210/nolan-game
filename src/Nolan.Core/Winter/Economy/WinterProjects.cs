using static Nolan.Core.Winter.Economy.Academy;
using static Nolan.Core.Winter.Economy.ProjectOffers;
using static Nolan.Core.Winter.Economy.WinterCalibration;

namespace Nolan.Core.Winter.Economy;

public sealed record ProjectChoice(string Id, string Label);
public sealed record ProjectView(string Title, string Detail, string[] History, ProjectChoice[] Choices)
{
    public required ProjectState Data { get; init; }
}

/// <summary>只读查账用。完成、验收、使用分别记录。天数从五月一日零时开始。</summary>
public sealed record ProjectState(WorksKind? Kind, int Elapsed, int? Completed, int? Accepted,
    WorksOffice Office, Academy Academy, decimal Freight, decimal StudyLimit, decimal StudyFunds,
    string OrderCity, int LaborDays, decimal Wages, int NewHomes, decimal Grain, decimal RailVolume);

public static partial class WinterMarket
{
    /// <summary>按选项重演单次独立工程。只有当前页列出的动作可以执行。人物篇章与操作顺序无关。</summary>
    public static ProjectView Projects(params string[] actions)
    {
        ArgumentNullException.ThrowIfNull(actions);
        var trial = new ProjectTrial();
        foreach (var action in actions) trial.Choose(action);
        return trial.View();
    }

    private sealed partial class ProjectTrial
    {
        private enum Page { Pick, Offers, Award, Site, Institute, Natural, Social, Funding, Account, Shop, End }
        private Page _page;
        private readonly List<string> _history = [];
        private readonly Dictionary<string, (string Label, Action Apply)> _buttons = [];
        private WorksKind? _kind;
        private Offer? _offer;
        private WorksOffice _office = Open();
        private PublicPurse _freight = new(Transit, Transit);
        private bool _ordered, _recheck, _credit, _repaid;
        private int _day;
        private int? _completed, _accepted;
        private WorkSection Site => _office.Sections[Main];
        private bool Rail => _kind == WorksKind.Rail;
        private bool Usable => Rail ? _office.UsableRoute([Main, Spur]) :
            _office.Sections.TryGetValue(Main, out var part) && part.Available;
        private string Project => _kind switch
        {
            WorksKind.Rail => "白榆运煤支线", WorksKind.Housing => "白榆工人住宅",
            WorksKind.Irrigation => "白榆引水渠", _ => "工务部与研究院"
        };

        internal void Choose(string action)
        {
            Describe();
            if (string.IsNullOrWhiteSpace(action) || !_buttons.TryGetValue(action, out var item))
                throw new ArgumentException("该项在当前工程阶段不可办理。", nameof(action));
            item.Apply();
            _history.Add(item.Label);
        }

        private void Add(string id, string label, Action action) => _buttons.Add(id, (label, action));
        private void Go(string id, string label, Page page) => Add(id, label, () => _page = page);
        private static string N(decimal value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        private string Describe()
        {
            _buttons.Clear();
            return _page switch
            {
                Page.Pick => Menu(),
                Page.Offers => BidsForSite(),
                Page.Award => Terms(),
                Page.Site => Field(),
                Page.Account => Account(),
                Page.Shop => Shop(),
                Page.Institute => Lab(),
                Page.Funding => ResearchFunding(),
                Page.Natural => Natural(),
                Page.Social => Social(),
                Page.End => Result(),
                _ => throw new InvalidOperationException()
            };
        }

        internal ProjectView View()
        {
            string detail = Describe();
            string title = _page switch
            {
                Page.Offers => Project + " · 名录", Page.Award => Project + " · 核准",
                Page.Account => Project + " · 收付", Page.Shop => "验收月 · 工地旁的商铺",
                Page.Institute => "研究院 · 两席并行",
                Page.Natural => "自然科学专席", Page.Social => "社会科学专席", Page.Funding => "研究院 · 经费与主持",
                Page.Site => $"{Project} · {(_accepted.HasValue ? "验收" : _day == 0 ? "开工" : $"第{_day}日")}",
                Page.End => Project + " · 验收记录", _ => Project
            };
            return new(title, detail, [.. _history], _buttons.Select(x => new ProjectChoice(x.Key, x.Value.Label)).ToArray())
                { Data = Snapshot() };
        }

        private string Menu()
        {
            void Pick(string id, WorksKind kind, string label) => Add(id, label, () => { _kind = kind; _page = Page.Offers; });
            Pick("rail", WorksKind.Rail, "运煤支线 · 正桥与接轨段");
            Pick("housing", WorksKind.Housing, "工人住宅 · 增设九十个床位");
            Pick("water", WorksKind.Irrigation, "引水渠 · 能否赶在汛前通水");
            return "五月一日。奥斯温已通过国策立项，工程由工务部排期。选一项试办，安排承建、调运和验收。研究院的两席可同时工作，另有科研经费。各案独立推演，不动用冬赈款。";
        }

        private string BidsForSite()
        {
            foreach (var choice in Bids.Where(b => b.Bid.Kind == _kind))
                Add(choice.Key, $"{choice.Name} · 日做{N(choice.Bid.Reserved)} · {choice.Price.Total:0}洛朗", () =>
                {
                    _offer = choice;
                    _ordered = false;
                    _page = Page.Award;
                });
            Add("map", "返回项目名录", () => { _kind = null; _offer = null; _page = Page.Pick; });
            return "投标价含开工、交付、验收三笔。日工作量已扣民间占用。中央预算16000，现款8500，可借7500。白榆配套上限1800。" +
                (Rail ? "报价只算正桥。接轨段由直属队另收中央2000，两段都验收才通车。工兵另须军令。" :
                 _kind == WorksKind.Housing ? "每户三人，等住房的工人有五十名。季度迁入要看验收后的床位。" :
                 $"开工后第{FloodDay}日入汛。届时已验收的水渠可护住八成受灾农田，误期不追补当年收成。");
        }

        private string Terms()
        {
            var offer = _offer!;
            var bid = offer.Bid;
            var total = offer.Price;
            decimal gap = Math.Max(0, total.Local - _office.Funding.Local.Budget);
            string condition = "";
            if (gap > 0)
            {
                condition = $"地方缺{N(gap)}，未落实前不能开工。";
                Add("share", $"双方改约，中央多负担{N(gap)}洛朗", () =>
                {
                    var stage = bid.Delivery;
                    _offer = offer with { Bid = bid with { Delivery = new(stage.Central + gap, stage.Local - gap) } };
                });
            }
            else if (offer.Military && !_ordered)
            {
                condition = "工兵须先取得调兵军令。";
                Add("order", "奥斯温签发专项工兵军令", () => _ordered = true);
            }
            else if (_office.Eligible(bid, true, _ordered))
            {
                Add("start", offer.Military ? "调派工兵 · 每工日补贴1洛朗" : "核准派工 · 日薪1洛朗", () => Start(false));
                if (!offer.Military) Add("union", "签订工会条款 · 日薪1.1洛朗", () => Start(true));
                condition = offer.Military ? "军令已发。工兵补贴按工日折算。" : "工钱从合同价内支付，工会协商改变分配。";
            }
            Go("bids", "暂缓，另选承建单位", Page.Offers);
            return $"{offer.Name}驻{offer.Unit.District}。日能力{N(offer.Unit.DailyCapacity)}，民建已占{N(offer.Unit.PrivateUse)}，本案占{N(bid.Reserved)}。共{N(bid.Work)}单位。" +
                $"中央{N(total.Central)}，地方{N(total.Local)}。开工、交付、验收各付{N(bid.Start.Total)}、{N(bid.Delivery.Total)}、{N(bid.Acceptance.Total)}洛朗。{condition}";
        }

        private void Start(bool union)
        {
            var office = _office.Award(_offer!.Bid with { UnionTerms = union }, true, true, _ordered);
            _office = Rail ? office.Award(SpurBid, true, true) : office;
            _page = Page.Site;
        }

        private string Field()
        {
            if (_accepted.HasValue)
            {
                Go("finish", "封存验收记录，查看实物去向", Page.End);
                Go("account", "对照承建工钱和两级实付", Page.Account);
                Go("lab", "查看研究成果，办理经费补足", Page.Institute);
                return Result();
            }
            if (_day == FirstDelay)
            {
                Add("hold", "原地等十日，按约付维持费", () => Advance(DelayDays, 0));
                Add("limited", "借道十日，日运半单位", () => Advance(DelayDays, .5m));
                Add("deliver", "动用机动款240，调车保运十日", () =>
                {
                    _freight = _freight.Due(Transit);
                    Advance(DelayDays, 4);
                });
                Go("lab", "安排研究，再决定调运", Page.Institute);
                return $"第20日，便道断了。{Progress()}接下来十日，运力限制每日工作量。停工每天维持费{N(Site.Terms.DailyHolding)}洛朗。" +
                    (_kind == WorksKind.Irrigation ? "洪水冲坏四单位，复工时先修复。" : "") +
                    (Rail ? "接轨段另有车道，照常施工。" : "") + "研究照常。";
            }
            if (Rail && _office.Sections[Spur].Phase == SitePhase.AwaitingInspection)
            {
                Add("spur", "接轨段验收，释放直属队", () => _office = _office.Inspect(Spur, true));
                Go("account", "核对两段拨款", Page.Account);
                Go("lab", "研究院 · 调整排期", Page.Institute);
                return "四十单位接轨段已交付。工务部已核过接轨文件，可单独验收。正桥未验收前，线路不能用于送煤。" + Progress();
            }
            if (Site.Phase == SitePhase.AwaitingInspection)
            {
                Add("inspect", "复核验收资料，签收并支付尾款", Inspect);
                if (!_recheck) Add("return", "退件补图，三日后复验", () =>
                {
                    _office = _office.Inspect(Main, false);
                    _recheck = true;
                    Advance(3, 4);
                });
                Go("account", "交付后核对已付款与尾款", Page.Account);
                Go("lab", "研究院 · 查看复核速度", Page.Institute);
                return $"第{_completed}日交付，工程量已足。尾款{N(Site.Terms.Acceptance.Total)}洛朗待验，尚未释放施工队。验收须核22份资料，每日一份，现提速{N(_school.Benefits.Verification * 100)}%。复核期间若结题，只调整余件。";
            }

            Add("next", _day == 0 ? "开工推进二十日" : "推进至下一处节点", ProgressToNext);
            if (_day == 0 && _school.Slots.All(id => id == null))
                Add("both", "两席开题 · 工法提速与表册复核", () =>
                    _school = _school.Assign(0, BridgeStudy.Id).Assign(1, Forms));
            else Add("day", "只过一日，单看一日的进度", () => Advance(1, 4));
            Go("lab", "研究院 · 选题、暂停或续研", Page.Institute);
            Go("account", "工程账 · 查看承建和资金", Page.Account);
            string line = Rail ? $"接轨段{N(_office.Sections[Spur].Completed)}/40，" : "";
            return $"{_offer!.Name}。{Progress()}{line}主段每日调配{N(Site.Terms.Reserved)}，工法提速{N(_school.Benefits.Construction * 100)}%，照此尚需{decimal.Ceiling(Site.Remaining / (Site.Terms.Reserved * (1 + _school.Benefits.Construction)))}日。" +
                $"自然席{Topic(0)}，社科席{Topic(1)}。工程与研究分别结算。";
        }

        private string Progress() => $"主段已做{N(Site.Completed)}/{N(Site.Terms.Work)}，待修{N(Site.Repair)}。";

        private void ProgressToNext()
        {
            int length = _day switch { < FirstDelay => FirstDelay - _day, < 40 when Rail => 40 - _day, < 50 => 50 - _day, _ => 20 };
            // 首日和第20日之间允许先在研究院选题。完成工作立刻结交付款，不能跳过验收。
            Advance(length, 4);
        }

        private void Advance(int days, decimal capacity)
        {
            for (int i = 0; i < days; i++)
            {
                bool working = Site.Phase == SitePhase.Underway;
                if (working)
                    _office = _office.Work(Main, DayMinutes, new(4, 4, capacity), _school.Benefits);
                if (Rail && _office.Sections[Spur].Phase == SitePhase.Underway)
                    _office = _office.Work(Spur, DayMinutes, new(1, 1, 1));
                StudyOneDay();
                _day++;
                if (_day == FirstDelay && _kind == WorksKind.Irrigation)
                    _office = _office.Damage(Main, 4);
                if (working && Site.Phase == SitePhase.AwaitingInspection)
                {
                    _completed = _day;
                    break;
                }
            }
        }

        private void Inspect()
        {
            decimal checkedForms = 0;
            while (checkedForms < 22)
            {
                checkedForms += 1 + _school.Benefits.Verification;
                Advance(1, 4);
            }
            _office = _office.Inspect(Main, true);
            _accepted = _day;
        }

        private string Account()
        {
            if (_accepted.HasValue) Go("shop", "跟着尾批工钱去商铺", Page.Shop);
            Go("back", "回到现场", Page.Site);
            var state = Snapshot();
            var funds = _office.Funding;
            decimal total = _office.Sections.Values.Sum(s => s.Paid);
            decimal city = CityLimit - funds.Local.Cash;
            return $"{_offer!.Name}主段工日{state.LaborDays}，工钱{N(state.Wages)}，已含在合同价。现占日能力{N(Site.Reserved)}，另有民建占{N(_offer.Unit.PrivateUse)}。" +
                $"工程实付{N(total)}，含维持费{N(Site.Holding)}。其中中央{N(total - city)}，市库{N(city)}。中央借款{N(funds.Central.Principal)}。调车另付{N(state.Freight)}洛朗。";
        }

        private string Shop()
        {
            // 主段工日的两成在验收月结清。个人原有收入只够其他开支，另须各买4洛朗物品。
            // 这些工钱已含在施工合同里。只重算消费与周转，不再次支取工程款。
            var wage = Snapshot();
            const int households = 20;
            var tail = WorkRoll.Assign(households, 0, wage.LaborDays / 5, households, wage.Wages / wage.LaborDays);
            var purchases = tail.Spend(4, _credit ? 4 : 0);
            decimal repaid = _repaid ? purchases.OnCredit : 0;
            if (!_credit) Add("credit", "同意赊销，比较销量和现款", () => _credit = true);
            else
            {
                if (!_repaid) Add("repay", "下月收回旧欠款，再看可采购额", () => _repaid = true);
                Add("coins", "对照只收现款", () => _credit = _repaid = false);
            }
            Go("account", "返回工程账", Page.Account);
            return $"{wage.OrderCity}20户分得尾批工钱{N(tail.Wages)}洛朗，已含在合同内。每户还要买4洛朗日用品。" +
                $"本月实收{N(purchases.Receipts)}，赊出{N(purchases.OnCredit)}，合计卖出{N(purchases.Sales)}，未满足{N(purchases.Unmet)}。" +
                $"下月收回{N(repaid)}，按原价补货可进{N(purchases.NextOrder(100, 1, repaid: repaid))}洛朗。还旧账不重计销售。";
        }

        private ProjectState Snapshot()
        {
            var data = new ProjectState(_kind, _day, _completed, _accepted, _office, _school, Transit - _freight.Cash,
                _budget.Total, _cash, "", 0, 0, 0, 0, 0);
            if (!_office.Sections.ContainsKey(Main)) return data;
            var (city, payroll) = _office.AllocateWork(Main, 20, 20, 3, 1, 1.1m, Site.Terms.UnionTerms);
            data = data with { OrderCity = city, LaborDays = payroll.Days, Wages = payroll.Wages };
            if (!Usable) return data;
            if (Rail) return data with { RailVolume = Delivery.Route(WinterFreight.FuelNeed,
                WinterFreight.RailCapacity, 30, 0, 0).Delivered };
            if (_kind == WorksKind.Housing)
            {
                var move = Migration.Quarter(20000, 185000, 50, 50, 60 + 90, 3, 64, 70);
                return data with { NewHomes = move.Workers };
            }
            var year = new CropYear(1000);
            for (int month = 1; month <= 10; month++)
            {
                if (month == 8) year = year.Affect("flood", .1m, .1m, _accepted <= FloodDay ? .8m : 0);
                year = year.CloseNext();
            }
            return data with { Grain = year.Available };
        }

        private string Result()
        {
            var s = Snapshot();
            string impact = _kind switch
            {
                WorksKind.Rail => $"两段验收，运煤可达{N(s.RailVolume)}单位，原线仅{WinterFreight.RailCapacity}。",
                WorksKind.Housing => $"下季试算，90个新床位让可迁入户数从{Migration.Quarter(20000, 185000, 50, 50, 60, 3, 64, 70).Workers}增至{s.NewHomes}。",
                _ => (_accepted <= FloodDay ? "汛前通水。" : "误过汛期。") + $"推算十月实收{N(s.Grain)}吨，常年1000吨。"
            };
            return $"交付第{_completed}日，验收第{_accepted}日。{impact}{s.OrderCity}主段工钱{N(s.Wages)}。施工队已释放。" +
                $"科研实付{N(_school.Ledger.Paid)}，应付{N(_school.Ledger.Payable)}，待补{N(_school.Ledger.Unapproved)}洛朗。";
        }
    }
}
