using Nolan.Core.Assembly;
using Nolan.Core.Winter.Office;
using Nolan.Core.Winter.Politics;

namespace Nolan.Core.Winter;

public static partial class WinterNegotiation
{
    private static readonly Lazy<ChancellorTenure>[] Tenures = Enum.GetValues<RemovalClause>()
        .Select(clause => new Lazy<ChancellorTenure>(() => ChancellorTrialData.Seated(
            ChancellorTrialData.Usual with { Removal = clause }, promise: false))).ToArray();

    private sealed partial class Session
    {
        private DecreeSession _court = null!;
        private ChancellorTenure? _tenure;
        private readonly HashSet<string> _objections = [];
        private readonly List<string> _vacancy = [];
        private bool _phase = true, _recalling, _retired, _explained, _handover, _canvassed, _appealed;
        private int _prestige, _withdrawal, _delay;
        private int? _ordered, _effective;
        private Politics.Division? _confirmation;
        private bool Chancellor => _tenure != null;
        private bool _requested => _tenure?.Requested != null;
        private bool Lost => _court.LostAt != null;
        private bool Chair => !Lost && _court.Desk.Chair;
        private int Confidence => _court.Trust[Observer.Crown];
        private int Reliance => _court.Desk.Dependence.Overall;
        private bool Preparing => _recalling && _withdrawal < 100;
        private int RecallPrice => Margin >= 2 ? 3 : 4;
        private int RecallDays => (100 - _withdrawal + 32) / 33 + _delay;
        private string Recall => Chancellor ? "准备罢免宰相" : "完全撤回主持敕令";
        private string Authority => Lost ? (_court.Links.CouncilSpeaker ? "已离任 · 仍任洛维恩议长" : "已离任 · 无议长职") :
            _tenure?.Terms.Removal switch
            {
                RemovalClause.Crown => "宰相在任 · 皇帝决定",
                RemovalClause.Report => "宰相在任 · 呈告交接",
                RemovalClause.Confirm => "宰相在任 · 议会确认",
                _ => _prior?.Partial == true ? "主持敕令 · 加强呈报" : "主持敕令有效"
            };

        private static void Require(bool ok)
        {
            if (!ok) throw new InvalidOperationException("交涉案的职权或手续不符。");
        }

        private void InitOffice(HearingPath? run)
        {
            _retired = run?.Campaign.Retired == true && !run.NeedsOwnSignature;
            _prestige = _prior?.Prestige ?? 75;
            if (_case is "direct" or "report" or "confirm" || run?.Conditions.Mandate == 1)
            {
                var clause = _case == "direct" ? RemovalClause.Crown :
                    _case == "report" ? RemovalClause.Report : RemovalClause.Confirm;
                _tenure = Tenures[(int)clause].Value.Fork();
                _tenure.AdvanceTo(Minute);
                _court = _tenure.Court;
            }
            else if (_case is "lost" or "alone" || _prior?.LostPower == true)
            {
                _court = WinterOffice.InheritWithdrawal(Minute);
                if (_case == "alone") _court.UpdateLinks(_court.Links with { CouncilSpeaker = false });
                if (_prior?.AdministrativeAction == "local") Require(_court.Take(CrisisPath.ConveneCouncil));
                Log("先前的撤令已经生效，不重查当时的门槛。");
            }
            else _court = ChancellorTrialData.Administration(Minute, true);

            Require(_court.Politics.Break(Date, true, true));
            _court.Politics.Apply(_court.Desk, _court.Desk.Mandate, Date, _case is "corrupt" or "missing");
            if (_prior?.Partial == true) Require(_court.Limit(DecreeLimit.Report, true));
            if (!Lost)
            {
                // 只试排此刻未在听证卷记载的私人信任与依赖。三次财政协调累计 9，第四次达到 12。
                Require(_court.Trust.Learn(Observer.Crown, "two-orders", Minute, 30 - Confidence));
                for (int n = 0; n < 3; n++) RecordDependence("prior-" + n, true);
            }
            if (_retired) Log("原篇已有亲自交接记录。本页不重新赋予御前收权权力。");
        }

        private void RecordDependence(string id, bool personal) =>
            Require(_court.Desk.Dependence.Record(id, Date.Year * 12 + Date.Month, Ministry.Finance, personal, true));

        private string Gate => !_phase || _retired ? "政治阶段不准收权。" :
            _prestige < 70 ? "威望不足 70。" : Confidence > 30 ? "奥斯温的信任高于 30。" :
            Reliance > 10 ? "中央行政依赖高于 10。" : "";
        private string RecallBlock => Gate != "" ? Gate : _royal != null ? "临时国策槽已占用。" :
            _points < RecallPrice ? $"御前不足 {RecallPrice} 点。" : "";

        private void BeginRecall()
        {
            _points -= RecallPrice;
            _withdrawal = _delay = 0;
            _recalling = true;
            Log($"{Recall}，已付 {RecallPrice} 点。四项条件须一直成立。");
        }

        private void CheckRecall()
        {
            if (!Preparing || Gate == "") return;
            Log($"{Gate}草案从 {_withdrawal} 归零，原职权仍在，成本不退。");
            _recalling = false;
            _withdrawal = _delay = 0;
        }

        private void AdvanceOffice()
        {
            bool before = Lost;
            if (_tenure != null) _tenure.AdvanceTo(Minute);
            else _court.AdvanceTo(Minute);
            if (before != Lost)
            {
                Require(Lost && _day == _effective);
                Log($"{(Chancellor ? "罢免令" : "完全撤令")}生效。中央职权交接，已发生的承诺和支出仍在。");
                HandOver();
            }
            CheckRecall();
            if (!Preparing) return;
            if (_delay > 0)
            {
                _delay--;
                Log("依异议复核一天，收权进度不变。");
                return;
            }
            _withdrawal = Math.Min(100, _withdrawal + 33);
            if (_withdrawal == 100) Log("草案办妥，只待奥斯温亲自决定。");
        }

        private void SignOrRequest()
        {
            Require(Gate == "" && _withdrawal == 100 && !Lost);
            _recalling = false;
            if (_tenure == null)
            {
                Require(_court.Sign(true, Minute + AdministrativeDesk.Day));
                SignedRecall();
                return;
            }
            Require(_tenure.ProposeDismissal(true));
            Log("奥斯温亲自提出罢免。原敕令不起作用，仍按本届相位条款执行。");
        }

        private void SignedRecall()
        {
            _ordered = _day;
            _effective = _day + 1;
            Log($"已亲署，第 {_effective} 日生效。此刻伊蕾娜仍在任。");
        }

        private void OfficeChoices()
        {
            if (_viewer == Role.Ilena)
            {
                if (Preparing && !_objections.Contains("trust"))
                    Add("counter", 2, "递交经核实的分工说明", "费 2 点。御前采信，信任增加 3，正在筹备的草案将取消。", () =>
                    {
                        _other -= 2;
                        _objections.Add("trust");
                        Require(_court.Trust.Learn(Observer.Crown, "explain", Minute, 3));
                        Log("伊蕾娜呈交分工说明，御前采信。");
                    }, _other < 2 ? "公主政治点不足。" : "");
                if (Preparing && !_appealed)
                    Add("stay", 2, "要求复核交接清单", "用 1 点，令筹备延缓一日。签发后不得阻滞生效。", () =>
                    {
                        _other--;
                        _appealed = true;
                        _delay++;
                        Log("伊蕾娜要求复核清单，草案延缓一日。");
                    }, _other < 1 ? "公主政治点不足。" : "");
                else if ((_ordered != null || Lost) && !_vacancy.Contains("petition"))
                    Add("stay", 2, "另送交接清单意见", "只能补充待办说明，不能撤销正式文书。", () =>
                    {
                        _vacancy.Add("petition");
                        Log("原决定照常生效，另附清单意见，待办有据可查。");
                    });
                if (Lost) AfterLoss();
                return;
            }
            if (Lost || _ordered != null || _retired) return;
            if (_requested)
            {
                Dismissal();
                return;
            }
            if (!Preparing)
                Add("recall", 2, Recall, $"占临时槽，费 {RecallPrice} 点。每日 33 进度，办到 100 待亲答。", BeginRecall, RecallBlock);

            // 演练替换一件已经发生的政治条件。只认有据的单次变化，避免反复收取收益。
            void Fact(string id, string label, string effect, Action act)
            {
                if (_objections.Contains(id)) return;
                Add(id, 2, label, effect, () =>
                {
                    _objections.Add(id);
                    act();
                    Log(label + "。" + effect);
                });
            }
            Fact("phase", "先议停争，暂停人事决定", "本阶段暂不允许收权。", () => _phase = false);
            Fact("prestige", "收下谴责案的送达回执", "试排威望降至 69。", () => _prestige = Math.Min(_prestige, 69));
            Fact("trust", "采信伊蕾娜的补充说明", "私人信任增加 3。", () =>
                Require(_court.Trust.Learn(Observer.Crown, "explain", Minute, 3)));
            Fact("depend", "把急件再交伊蕾娜协调", "财政依赖增加 3。", () => RecordDependence("last", true));
            if (Gate != "")
                Add("restore", 2, "重开会议，御前接回分工", "另费 1 点，办齐更正、公示和移交。恢复门槛不恢复草案。", () =>
                {
                    _points--;
                    _phase = true;
                    _prestige = Math.Max(_prestige, 70);
                    if (Confidence > 30) Require(_court.Trust.Learn(Observer.Crown, "rebuttal", Minute, -3));
                    if (Reliance > 10) RecordDependence("separate", false);
                    Log("复核完成，符合条件的草案须从头办理。");
                }, _points < 1 ? "御前政治点不足。" : "");
        }

        private void Dismissal()
        {
            var office = _tenure!;
            string block = "";
            if (office.Terms.Removal == RemovalClause.Report && office.Reported == null)
            {
                block = "还须呈告并完成交接。";
                if (!_explained) Add("explain", 2, "向议会呈告罢免理由", "只完成说明，原职权仍在。", () =>
                {
                    _explained = true;
                    Log("已向议会说明理由，尚待交接。");
                });
                else Add("handover", 2, "核对交接并登记呈报", "核实已呈告和实际交接安排，仍待下令。", () =>
                {
                    _handover = true;
                    Require(office.Report(_explained, _handover));
                    Log("已呈告并办妥交接手续，正式离任仍待命令生效。");
                });
            }
            if (office.Terms.Removal == RemovalClause.Confirm && office.Confirmed == null)
            {
                block = _confirmation != null ? "本届议会已否决，不得擅令离任。" : "尚缺议会确认。";
                if (_confirmation == null)
                {
                    if (!_canvassed)
                        Add("canvass", 2, "先给两位议员补交说明", "费 2 点，两位改为支持罢免。与二十城联署分开。", () =>
                        {
                            _points -= 2;
                            _canvassed = true;
                            Log("两位议员收到了说明，并明确支持罢免。");
                        }, _points < 2 ? "御前政治点不足。" : "");
                    Add("vote", 2, "登记全院确认票", _canvassed ? "预计 24 赞成、22 反对。" : "预计 22 赞成、24 反对，本案不得重唱。", () =>
                    {
                        var seats = Enumerable.Range(1, 46).Select(i => $"member-{i:00}").ToArray();
                        var house = new Chamber(ChancellorTrialData.House, seats.Select(id => new Deputy(id, null, "trial")), []);
                        var ballots = seats.Select((member, index) => (member, index)).ToDictionary(
                            s => new Speaker(s.member, true), s => s.index < (_canvassed ? 24 : 22) ? Ballot.Yes : Ballot.No);
                        _confirmation = house.Divide("dismiss", office.Terms.Version, AssemblyMatter.Ordinary, seats, ballots);
                        bool approved = _confirmation.Result == DivisionResult.Accepted;
                        Require(office.Confirm(approved) == approved);
                        Log($"议会确认票 {_confirmation.Yes} 赞成、{_confirmation.No} 反对。{(approved ? "通过，仍须下令。" : "否决，宰相留任。")}");
                    });
                }
            }
            Add("order", 2, "正式签发罢免令", "次日生效，届时才失去中央执政地位。", () =>
            {
                Require(office.OrderDismissal(Minute + AdministrativeDesk.Day));
                SignedRecall();
            }, block);
        }

        private void AfterLoss()
        {
            void Option(CrisisPath path, string id, int tab, string title, string effect)
            {
                if (_court.History.Contains(path)) return;
                Add(id, tab, title, effect, () =>
                {
                    Require(_court.Take(path));
                    if (path == CrisisPath.CityStatement && !_cityClosed)
                        _cities["洛维恩"] = _cities["洛维恩"].Move("Neutral", "Ilena", 7);
                    Log(title + "。" + effect);
                }, _court.Can(path) ? "" : path == CrisisPath.ConveneCouncil
                    ? "不在洛维恩市议会议长任内。" : "须先有对应的政治联系或会议记录。");
            }
            Option(CrisisPath.ConveneCouncil, "council", 2, "召集洛维恩市议会", "只行使现有市议会议长职权。");
            Option(CrisisPath.ContactColleague, "contact", 2, "以私人身份联络旧同僚", "不调阅中央卷宗。");
            Option(CrisisPath.ParliamentaryAppeal, "appeal", 2, "请议会友人代呈意见", "不占用部门，也不保证获票。");
            if (!_cityClosed)
                Option(CrisisPath.CityStatement, "statement", 3, "请洛维恩议会发表声明", "本城部分中立者转为支持公主。");
        }
    }
}
