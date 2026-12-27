using Nolan.Core.Winter.Office;
using static Nolan.Core.Winter.Office.AdministrativeDesk;

namespace Nolan.Core.Winter;

public static partial class WinterNegotiation
{
    private sealed partial class Session
    {
        private sealed record Work(string Id, string Seat, string Title, int Begin, int Days);
        private readonly Dictionary<string, Work> _jobs = [];
        private readonly HashSet<string> _completed = [];
        private AdministrativeDesk _desk = null!;
        private OfficeDossier _papers = null!;
        private bool _traced, _proven, _referred, _paid, _cityCounter;
        private const int Freight = 120;
        private Work? _royal => _jobs.GetValueOrDefault("御前");
        private bool HasWork => _jobs.Count != 0 || Preparing || _effective > _day;
        private bool Inquiry => _case is "corrupt" or "missing";
        private bool Coordinated => _completed.Contains("fund") && _completed.Contains("dispatch");
        private string PaymentBlock => _retired ? "原篇已交接。" : !Chair ? "已无中央调度权。" :
            _budget < Freight ? "没有核准这笔运费的预算。" : _cash < Freight ? "现款不足，不能凭批件付款。" : "";

        private void InitDesk()
        {
            _desk = new([
                new("dispatch", 2 * Day, [], [], Cost: 2),
                new("ledger", Day, [Ministry.Finance], [], Cost: 1),
                new("wagons", Day, [Ministry.Relief], [], Cost: 1),
                new("inquire", Day, [], [], Cost: 2, CrownInquiry: true)
            ], _other, minute: Minute);
            _desk.SetMandate(_court.Desk.Mandate, _court.Politics.Rupture != null, Inquiry);
            var records = new List<OfficePaper>();
            if (Inquiry) records.Add(new("receipt", "旧承运款回单", "irena", 0, Minute, RecordSource.PayeeTrace));
            if (_case == "corrupt") records.Add(new("contract", "私下交换约定", "irena", 0,
                Minute + Day, RecordSource.None, PaperRoute.Sealed));
            _papers = new("irena", records);
        }

        private static bool Department(string id) => id is "ledger" or "wagons";
        private static bool Administrative(string id) => Department(id) || id is "dispatch" or "inquire";
        private void WorkChoice(string id, int tab, string seat, string name, int cost, int duration,
            string text, string obstacle = "")
        {
            if (_completed.Contains(id) || _jobs.GetValueOrDefault(seat)?.Id == id) return;
            bool crown = seat == "御前";
            string block = obstacle != "" ? obstacle :
                _jobs.ContainsKey(seat) || crown && Preparing ? $"{seat}正在办理另一项事务。" :
                (crown ? _points : _other) < cost ? "政治点不足。" :
                Administrative(id) && _desk.Inspect(id) != OfficeBlock.None ? "此时职权或部门空位不足。" : "";
            Add(id, tab, name, $"{cost} 点 · {duration} 日。{text}", () =>
            {
                if (Administrative(id))
                {
                    decimal before = _desk.PoliticalPoints;
                    Require(_desk.Start(id) == OfficeBlock.None && before - _desk.PoliticalPoints == cost);
                }
                if (crown) _points -= cost;
                else _other -= cost;
                _jobs[seat] = new(id, seat, name, _day, duration);
                Log($"{seat}在办「{name}」。");
            }, block);
        }

        private void TaskChoices()
        {
            if (_viewer == Role.Oswin)
            {
                WorkChoice("fund", 1, "御前", "核准冬赈运费支用", 2, 2,
                    "须公主安排发运，两部核实后才付 120 洛朗。", PaymentBlock);
                return;
            }
            if (!Chair) return;
            WorkChoice("dispatch", 1, "公主", "协调冬赈发运", 2, 2,
                "占一项重大方向。还须御前核准和两部备妥。", PaymentBlock);
            WorkChoice("ledger", 1, "财政部", "备妥运费分款清单", 1, 1, "只占财政部的部门槽。");
            WorkChoice("wagons", 1, "救济部", "核对承运车辆名册", 1, 1, "只占救济部的部门槽。");
            if (!Inquiry) return;
            if (!_papers.HasOriginal("receipt") && !_referred)
                Add("receipt", 1, "另调旧承运款回单", "4 点。只证明收款人，不是铎林案卷里的材料。", () =>
                {
                    Require(_desk.Request(OfficeAction.CheckContract, "receipt") == OfficeBlock.None);
                    Require(_papers.Receive("receipt", Minute, _desk.Mandate));
                    _other -= 4;
                    VerifyProof();
                }, _other < 4 ? "公主政治点不足。" : "");
            WorkChoice("inquire", 1, "公主", "专查御前承运交易", 2, 1, "已正式决裂，另获调查权。仍要核实原件。");
            if (_desk.IsCompletedCrownInquiry("inquire") && !_traced)
                Add("trace", 1, "依法调取私约原件", "照来文簿寻原件，未必仍有存留。", () =>
                {
                    _traced = true;
                    _papers.Receive("contract", Minute, _desk.Mandate, unsealed: true);
                    VerifyProof();
                });
            if (_proven && !_referred)
                Add("refer", 1, "将查实的交换密呈", "原件随卷移交。未向公众发布，也不换取地方支持。", () =>
                {
                    Require(_papers.ReturnOriginal("receipt") && _papers.ReturnOriginal("contract"));
                    _referred = true;
                });
        }

        private void VerifyProof()
        {
            var record = new ProcurementRecord(Inquiry, Inquiry, _papers.Receipt("receipt"),
                _case == "corrupt" ? 0 : null, _papers.Receipt("contract"));
            _proven |= record.ExchangeProven(_desk, "inquire");
        }

        private void TownTasks()
        {
            if (_viewer == Role.Oswin)
            {
                if (!_retired)
                    WorkChoice("courtElm", 3, "御前", "派人向白榆说明调度", 2, 1, "从中立者中争取御前支持。");
                return;
            }
            WorkChoice("visit", 3, "公主", Chair ? "亲赴白榆陈说异议" : "循私人关系争取白榆", 2, 1,
                "争取原倾向御前者。法律效力和既有答复不变。");
            if (Preparing && !_cityCounter)
                Add("shift", 3, "核收白榆的改议", "1 点。部分御前支持转向公主。易手会拖慢草案，不使四项失效。", () =>
                {
                    _other--;
                    _cityCounter = true;
                    MoveElm("Oswin", "Ilena", 4);
                }, _other < 1 ? "公主政治点不足。" : "");
        }

        private void MoveElm(string from, string to, int amount)
        {
            if (_cityClosed)
            {
                Log("地方争取已收束。来函只留档，不改变原卷。");
                return;
            }
            string before = Elm;
            _cities["白榆"] = _cities["白榆"].Move(from, to, amount);
            if (before == Elm) Log($"白榆倾向仍为{Elm}。");
            else
            {
                bool delay = Preparing && before == "御前";
                if (delay) _delay++;
                Log($"白榆由{before}转为{Elm}。" + (delay ? "草案复核多用一日，进度保留。" : ""));
            }
        }

        private void AdvanceTasks()
        {
            _desk.AdvanceTo(Minute);
            foreach (var work in _jobs.Values.Where(w => w.Begin + w.Days <= _day).ToArray())
            {
                _jobs.Remove(work.Seat);
                _completed.Add(work.Id);
                if (Administrative(work.Id)) Require(_desk.CompletedAt(work.Id) != null);
                Log($"{work.Seat}办结「{work.Title}」。");
                switch (work.Id)
                {
                    case "courtElm": MoveElm("Neutral", "Oswin", 5); break;
                    case "visit": MoveElm("Oswin", "Ilena", 4); break;
                    case "inquire": VerifyProof(); break;
                }
            }
            if (_paid || !Coordinated || !_completed.Contains("ledger") || !_completed.Contains("wagons")) return;
            if (PaymentBlock != "") return;
            _paid = true;
            _budget -= Freight;
            _cash -= Freight;
            Log($"双方依批件实付冬赈运费 {Freight} 洛朗，承运人收讫。此前分歧和承诺各自保留。");
        }

        private void HandOver()
        {
            _desk.SetMandate(_court.Desk.Mandate, true, false);
            foreach (var work in _jobs.Values.Where(w => w.Id is "dispatch" or "inquire").ToArray())
            {
                _jobs.Remove(work.Seat);
                Log($"「{work.Title}」移交待处置，公主不再主办，也不自动认作完成。");
            }
            _papers.ReturnOriginal("receipt");
            _papers.ReturnOriginal("contract");
            if (_jobs.Values.Any(w => Department(w.Id))) Log("两部依原有手续继续办理已交事务，公主不能另派新差。");
        }

        private IEnumerable<NegotiationTask> Tasks()
        {
            if (Preparing || _recalling)
                yield return new("御前", Recall, _withdrawal, 100, RecallDays);
            foreach (var work in _jobs.Values)
                yield return new(work.Seat, work.Title, _day - work.Begin, work.Days, work.Begin + work.Days - _day);
            if (!_closed && _direction != "")
                yield return new("接续", _last == "" ? "递交最终决定" : _last == "meet" ? "亲见对案" : "递送回函",
                    _finalAt == _day ? 1 : 0, 1, _finalAt - _day);
        }
    }
}
