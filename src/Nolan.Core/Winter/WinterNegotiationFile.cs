using Nolan.Core.Winter.Office;
using Nolan.Core.Winter.Politics;

namespace Nolan.Core.Winter;

public static partial class WinterNegotiation
{
    private sealed partial class Session
    {
        private readonly Dictionary<string, ElmPie> _cities = new(StringComparer.Ordinal);
        private (int Oswin, int Ilena, int Neutral) Counts => ElmContest.Tally(_cities.Values);
        private int Margin => Counts.Oswin - Counts.Ilena;
        private bool _cityClosed, _delegation, _opposed, _oldBroken, _cityDelivered, _oldTable;
        private readonly List<(string City, Role Who, int Due)> _pending = [];
        private int? _oldDue;
        private int? _sent, _answered, _promised, _authorized, _delivered, _inspected;
        private string _answer = "", _source = "", _recipient = "帝国法院";
        private bool _broken, _accepted, _compensation;
        private PoliticalPromises _optional = new();
        private const string Review = "winter-copy";
        private PromiseStatus? Optional => _optional.Items.GetValueOrDefault(Review)?.Status;
        private bool OriginalFiled => _delivered.HasValue || _prior is { Transferred: true };
        private bool AlreadySettled => _prior is { Settled: true };
        private bool Broken => _broken || _oldBroken || Optional == PromiseStatus.Broken;
        private static string Side(string side) => side == "Oswin" ? "御前" : side == "Ilena" ? "公主" : "中立";
        private string Elm => Side(_cities["白榆"].Lead);

        private void InitCities(HearingPath? run)
        {
            if (run != null)
            {
                var table = run.CityTable();
                foreach (var city in table.Board.Cities) _cities.Add(city.Name, city.Pie);
                _cityClosed = table.Closed || _settled;
                _other -= table.IlenaSpent;
                _oldBroken = _prior!.CityBroken;
                _cityDelivered = _prior.CityDelivered;
                _oldTable = _prior.Promised || _prior.CityDueAt != null;
                if (!_oldBroken && !_cityDelivered && _prior.CityDueAt is long due)
                    _oldDue = 12 + (int)Math.Ceiling((due - _origin) / (decimal)AdministrativeDesk.Day);
                foreach (var p in table.Board.Pledges)
                {
                    if (p.Status == "broken") _oldBroken = true;
                    if (p.Status == "pending") _pending.Add((p.City, p.Role == "Oswin" ? Role.Oswin : Role.Ilena,
                        12 + p.Due - table.Board.Day));
                }
                Log($"照录二十城倾向。{(_cityClosed ? "原卷地方交涉已经收束。" : "延用各城当下倾向。")}" +
                    (table.Signed ? "既定交接文书及已付代价不再重算。" : ""));
                if (_oldBroken) Log("先前已有失约记录。后来的妥协不会把它抹去。");
                if (_oldTable && !_cityDelivered && !_prior.CityBroken && _oldDue == null)
                    Log("另有白榆本城核对表的旧诺。原卷尚未定下送达日，可先履行。");
                return;
            }
            int a = _case == "few" ? 7 : 9, b = _case is "few" or "advantage" ? 5 : 7;
            // §06 四十五的合成席面仅改变本案起点。沿用二十城名册、严格领先和比例守恒。
            foreach (var city in ElmContest.Read(0, "Oswin", []).Cities.OrderByDescending(c => c.Name == "白榆"))
                _cities[city.Name] = _cities.Count < a ? new(38, 35, 27) :
                    _cities.Count < a + b ? new(33, 38, 29) : new(32, 31, 37);
            Log($"试排起局，御前 {a} 城，公主 {b} 城，中立 {20 - a - b} 城。");
        }

        private void InitFile()
        {
            _accepted = _prior?.CourtAccepted ?? true;
            if (AlreadySettled)
            {
                _recipient = _prior!.Recipient;
                if (_prior.Investigated)
                {
                    _inspected = 12;
                    _compensation = _prior.Proposed;
                    Log("原卷已办查验，沿用原认定和赔偿进度，不重办查验。");
                }
                Log($"原卷已撤回冲突命令，收件方为{_recipient}。" +
                    (OriginalFiled ? "原件已收到。" : "手续已定，仍须实交。"));
            }
            else Log(_accepted ? "法院已受理。清单待交，第 18 日查验。" : "两令俱达。铎林尚待法院受理。");
        }

        private void FileChoices()
        {
            if (_viewer == Role.Ilena)
            {
                if (!_opposed && _sent != null && _authorized == null && !_settled)
                    Add("oppose", 0, "另陈反对保管办法的意见", "对白榆提出异议。已出的答复不改，未出的答复会受影响。", () =>
                    {
                        _opposed = true;
                        Log("伊蕾娜反对保管条款。各方意见分列，已经履行的冬赈照旧。");
                    });
                if (_inspected != null && OriginalFiled && !_compensation)
                    Add("claims", 0, "向家属递交索偿手续说明", "只告知如何另案申请。未获授权不代家属联署，也不发放赔款。", () =>
                    {
                        _compensation = true;
                        Log("已发送索偿说明。赔偿仍另须审理、立法及拨款。");
                    });
                return;
            }
            if (!_settled && _sent == null && _day < 15)
                Add("offer", 0, "请白榆担保原件保管", "将清单送交白榆市议会。第 15 日答复，只担保保管，不准代交原件。", () =>
                {
                    _sent = _day;
                    Log("奥斯温送出保管清单。白榆待答，收件官尚未放行。");
                });
            if (_sent != null && _answered == null && _day == 14)
                Add("refuse", 0, "另试白榆今日已明确拒绝", "提前收到对原清单的明确拒函。明日即使局势改变，仍以这份答复为准。", () =>
                    Answer(false, "白榆市议会明确拒函"));
            if (_answer == "接受" && _promised == null && _day < 18)
                Add("promise", 0, "另签交卷承诺", "奥斯温承诺第 18 日查验前让帝国法院收到原件。仍须亲署放行。", () =>
                {
                    _promised = _day;
                    Log("奥斯温向法院承诺查验前交齐原件。保管担保和交卷承诺分列。");
                });
            if (!_settled && _accepted && _authorized == null && (_answered != null || _day >= 15))
                Add("authorize", 0, "撤回封存令，签发移交文书", _answer == "接受" ?
                    "由当事各方按担保清单办妥和解。档案官仍得交件。" :
                    "不再坚持地方担保。由当事各方另据法院清单和解，仍须交件。", () =>
                {
                    _authorized = _day;
                    _settled = _cityClosed = true;
                    Log("撤回冲突命令，另署本案移交文书。调卷已和解，兄妹政治决裂仍在。");
                });
            if ((_authorized != null || AlreadySettled) && !OriginalFiled)
                Add("deliver", 0, $"核对{_recipient}的收讫", "核实档案官交件、对方验收。此前已经记下的失约仍在。", () =>
                {
                    _delivered = _day;
                    Log($"{_recipient}已收取清单所列原件。核收不代替调查、认定或公开。");
                });
            if (Optional == null && _day < 18)
                Add("optional", 0, "另接一件限期差事", "第 18 日前给承运人发一份运费复核通知。独立计时，未接不误期。", () =>
                {
                    _optional = _optional.Accept(new(Review, "承运人", "另发复核通知", Review,
                        PromiseTarget.IssueReview, Date.AddDays(18 - _day), "记一项失约", 1), Date);
                    Log("另接了给承运人发复核通知的差事。");
                });
            else if (Optional == PromiseStatus.Pending)
                Add("notify", 0, "签发承运复核通知", "花 1 政治点。只完成这件限期差事。", () =>
                {
                    _points--;
                    _optional = _optional.RecordExecution(Review, PromiseTarget.IssueReview, Date);
                    Log("复核通知签发。给承运人的另约已履行。");
                }, _points < 1 ? "御前还差 1 点。" : "");
        }

        private void Answer(bool accepted, string source)
        {
            if (_sent == null || _answered != null) throw new InvalidOperationException("没有待答提议。");
            _answer = accepted ? "接受" : "拒绝";
            _answered = _day;
            _source = source;
            Log($"{source}，{_answer}第 {_sent} 日所议的保管担保。原件未动，查验日不变。");
        }

        private void AdvanceFile()
        {
            if (!_accepted && !_settled && _day == 13)
            {
                _accepted = true;
                Log("帝国法院受理铎林的权限争议，定第 18 日查验。原件尚未移交。");
            }
            if (_day == 15 && _sent != null && _answered == null)
            {
                int support = Margin + (_delegation ? 2 : 0) - (_opposed ? 2 : 0);
                Answer(support >= 2 && Counts.Oswin >= 8, $"白榆到期答复（御前 {Counts.Oswin} 城，净议价 {support:+0;-0;0}）");
            }
            if (_day == 18 && _inspected == null)
            {
                _inspected = _day;
                _broken = _promised != null && !OriginalFiled;
                Log($"{_recipient}查验，{(OriginalFiled ? "原件在案" : "原件未到")}。" +
                    (_broken ? "奥斯温未照承诺交付，已记失约。" : _promised == null ? "" : "交卷承诺已履行。"));
            }
            if (_day == 18 && Optional == PromiseStatus.Pending)
            {
                _optional = _optional.CloseDay(Date);
                if (Optional == PromiseStatus.Broken) Log("承运复核通知未发，另记这件差事的失约。");
            }
            if (_day >= _oldDue && !_cityDelivered)
            {
                _oldDue = null;
                _oldTable = false;
                _oldBroken = true;
                Require(_court.Trust.Learn(Observer.House, "elm-overdue", Minute, -2));
                Log("原卷约定另送的白榆核对表过期，照旧约记失约，议会信任减二。");
            }
            foreach (var row in _pending.Where(x => x.Due < _day).ToArray())
            {
                _pending.Remove(row);
                _oldBroken = true;
                Log($"{Side(row.Who.ToString())}未依原约送达{row.City}复核函。");
            }
        }

        private void CityChoices()
        {
            if (_oldTable && !_cityDelivered && _prior?.CityBroken != true && _viewer == Role.Oswin)
                Add("old", 3, "履行给白榆的旧诺", (_oldDue != null ? $"第 {_oldDue} 日前" : "依原先承诺") +
                    "送到去名表。原约费用不再收取。", () =>
                {
                    _cityDelivered = true;
                    Log("白榆收到原卷所约的本城冬赈费用核对表。");
                });
            foreach (var row in _pending.Where(p => p.Who == _viewer))
                Add("keep" + row.City, 3, $"信差送达{row.City}复核函", $"第 {row.Due} 日以前，原承诺只履行一次。", () =>
                {
                    _pending.Remove(row);
                    Log($"{row.City}收到原约复核函。");
                });
            if (_cityClosed) return;
            if (_viewer == Role.Oswin && !_delegation && _day < 15)
                Add("delegate", 3, "请支持御前的城市联署", "试排需 8 城，花 1 点。保管议价增加 2，不能给中央多添一票。", () =>
                {
                    _points--;
                    _delegation = true;
                    Log("地方联署已经到件。议价增加 2，白榆仍另作正式答复。");
                }, Counts.Oswin < 8 ? "御前不足 8 城。" : _points < 1 ? "御前政治点不足。" : "");
            TownTasks();
        }
    }
}
