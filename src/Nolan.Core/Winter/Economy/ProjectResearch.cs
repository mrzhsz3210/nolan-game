using static Nolan.Core.Winter.Economy.Academy;
using static Nolan.Core.Winter.Economy.ProjectOffers;
using static Nolan.Core.Winter.Economy.WinterCalibration;

namespace Nolan.Core.Winter.Economy;

public static partial class WinterMarket
{
    private sealed partial class ProjectTrial
    {
        private Academy _school = new(Topics, Patron.Emperor, Day(FirstMonth) * DayMinutes);
        private BudgetPlan _budget = new(new Dictionary<BudgetItem, Allocation> { [BudgetItem.Research] = new(400, 0) });
        private decimal _cash = 300;

        // 每天先按日初有效技术推进在建事务。科研在同一日终独立结算，下一分钟起只影响尚未完成的工作。
        private void StudyOneDay()
        {
            _school = _school.AdvanceTo(_school.Minute + DayMinutes);
            SettleStudies();
        }

        private void SettleStudies()
        {
            var before = _school.Ledger;
            var used = before.Payable + before.Paid;
            _school = _school.Settle(_budget.Total - used, _cash - before.Paid);
            _budget = _budget.Record(BudgetItem.Research, _school.Ledger.Paid - before.Paid);
        }

        private static string NameOf(string id) => id switch
        {
            Cloth => "耐用织物", Forms => "表册初核", Ledger => "表册复核", _ => "构件标准化"
        };

        private string Topic(int slot) => _school.Slots[slot] is { } id ? NameOf(id) : "空闲";
        private static string Host(Patron who) => who == Patron.Emperor ? "奥斯温" : "伊蕾娜";

        private string Lab()
        {
            Go("natural", "自然席 · 工法与织物", Page.Natural);
            Go("social", "社科席 · 表册核验", Page.Social);
            Go("funds", "核对经费与主持安排", Page.Funding);
            Go("back", _accepted.HasValue ? "回看验收记录" : "回到工地，按日推进", Page.Site);
            var effect = _school.Benefits;
            var bill = _school.Ledger;
            return $"第{_day}日。{Host(_school.Host(0))}主持自然席，{Topic(0)}。{Host(_school.Host(1))}主持社科席，{Topic(1)}。" +
                $"工法提速{N(effect.Construction * 100)}%，验收核对提速{N(effect.Verification * 100)}%，稳定度加{N(effect.Stability)}点。" +
                $"科研实付{N(bill.Paid)}，应付{N(bill.Payable)}，待补{N(bill.Unapproved)}。暂停保留进度。";
        }

        private string DescribeStudy(int slot, string id)
        {
            var plan = _school.Plan[id];
            long work = _school.Worked.GetValueOrDefault(id);
            string name = NameOf(id);
            string status = _school.Completed.TryGetValue(id, out var patron) ? Host(patron) + "结题" :
                _school.Slots[slot] == id ? "在研" : work > 0 ? "暂停" : "待选";
            if (!_accepted.HasValue && !_school.Completed.ContainsKey(id) &&
                (plan.Prerequisite == null || _school.Completed.ContainsKey(plan.Prerequisite)))
            {
                if (_school.Slots[slot] == id) Add("pause", "暂停" + name, () => _school = _school.Pause(slot));
                else if (_school.Slots[slot] == null) Add(id, (work > 0 ? "续研" : "安排") + name,
                    () => _school = _school.Assign(slot, id));
            }
            return $"{name}{status}，{work / DayMinutes}/{plan.Duration / DayMinutes}日，每月{N(plan.MonthlyCost)}洛朗。";
        }

        private string Natural()
        {
            string projects = DescribeStudy(0, BridgeStudy.Id) + DescribeStudy(0, Cloth);
            Go("lab", "返回研究院", Page.Institute);
            Go("site", "回到工地", Page.Site);
            return projects + "构件标准化使主段余下施工加快25%，承建单位能力不变。耐用织物提高稳定度1点。停研后可换题，暂停时不计新费用。";
        }

        private string Social()
        {
            string projects = DescribeStudy(1, Forms) + DescribeStudy(1, Ledger);
            Go("lab", "返回研究院", Page.Institute);
            Go("site", "回到工地", Page.Site);
            return projects + "初核成果将验收核对速度与准确率提高5%。结题后可研复核，效果提升至10%，同系取最高代。审批和签收仍须另办。";
        }

        private string ResearchFunding()
        {
            if (_budget.Total == 400)
                Add("grant", "议会批准追加科研额度1200洛朗", () =>
                {
                    _budget = _budget.Supplement(BudgetItem.Research, 1200, true);
                    SettleStudies();
                });
            if (_cash == 300)
                Add("cash", "国库落实科研现款1300洛朗", () =>
                {
                    _cash += 1300;
                    SettleStudies();
                });
            if (!_accepted.HasValue)
            {
                var other = _school.Current == Patron.Emperor ? Patron.Princess : Patron.Emperor;
                Add("handover", $"改由{Host(other)}统筹两席", () => _school = _school.Transfer(other));
            }
            Go("lab", "返回研究院", Page.Institute);
            var bill = _school.Ledger;
            return $"科研专账额度{N(_budget.Total)}，已到现款{N(_cash)}。实付{N(bill.Paid)}，应付未付{N(bill.Payable)}，待补授权{N(bill.Unapproved)}洛朗。" +
                $"经费不足照常推进。{Host(_school.Current)}可安排两席。交接保留进度及原有结题署名。";
        }
    }
}
