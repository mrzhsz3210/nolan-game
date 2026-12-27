namespace Nolan.Core.Winter.Politics;

/// <summary>第 46 章二十城。每次只重放本次危机同一分支中、截至当天的有序调令。</summary>
public static partial class ElmContest
{
    public static (int Oswin, int Ilena, int Neutral) Tally(IEnumerable<ElmPie> cities)
    {
        ArgumentNullException.ThrowIfNull(cities);
        int court = 0, office = 0, neutral = 0;
        foreach (var city in cities)
        {
            ArgumentNullException.ThrowIfNull(city);
            switch (city.Lead)
            {
                case Emperor: court++; break;
                case Princess: office++; break;
                default: neutral++; break;
            }
        }
        return court + office + neutral == Profiles.Length
            ? (court, office, neutral) : throw new ArgumentException("Exactly twenty towns are required.");
    }

    public static ElmContestView Read(int day, string role, IEnumerable<ElmOrder> orders, ElmContestStart? start = null)
    {
        ArgumentNullException.ThrowIfNull(orders);
        ArgumentOutOfRangeException.ThrowIfNegative(day);
        if (role is not (Emperor or Princess)) throw new ArgumentException("Unknown viewer.", nameof(role));
        var initial = start ?? new();
        if (initial.OswinPoints < 0 || initial.IlenaPoints < 0 || initial.ElmDelivered is < 0 or > 1000)
            throw new ArgumentOutOfRangeException(nameof(start));

        var board = new Board(initial);
        foreach (var order in orders)
        {
            ArgumentNullException.ThrowIfNull(order);
            if (order.Day > day) break;
            board.Advance(order.Day);
            board.Apply(order);
        }
        board.Advance(day);
        return board.View(role);
    }

    private sealed class Place(Profile profile, ElmContestStart start)
    {
        internal readonly Profile Profile = profile;
        internal ElmPie Pie { get; private set; } = profile.Opening(start);
        internal readonly HashSet<string> Events = [];
        internal readonly Dictionary<(string Role, string Key), long> Ready = [];
        internal readonly Dictionary<string, int> Gains = [];
        internal readonly Dictionary<string, int> Requests = [];
        internal bool CanPress => Profile.Name is "洛维恩" or "铎林";
        internal bool Visited;
        internal string Trend { get; private set; } = "";

        internal void Shift(params ReadOnlySpan<(string From, string To, decimal Amount)> changes)
        {
            var directions = new List<string>(changes.Length);
            foreach (var (from, to, amount) in changes)
            {
                if (Pie.Share(from) <= 0 || amount == 0) continue;
                Pie = Pie.Move(from, to, amount);
                directions.Add($"{NameOf(from)} → {NameOf(to)}");
            }
            if (directions.Count > 0) Trend = string.Join("、", directions);
        }

        // 共同受益时在实有的中立份额内按比例分，不让列在最前的一方占尽余数。
        internal void Joint(string first, decimal firstPart, decimal secondPart)
        {
            decimal amount = Math.Min(Pie.Neutral, firstPart + secondPart);
            decimal one = amount * firstPart / (firstPart + secondPart);
            Shift((Neither, first, one), (Neither, Other(first), amount - one));
        }

        internal void Natural(int weeks)
        {
            if (Profile.Drift != Neither)
            {
                Shift((Neither, Profile.Drift, weeks * .5m));
                return;
            }
            // 跨周推进只需拆出最后一个仍有转移的周界，使趋势文字与逐周打开时一致。
            int last = Math.Min(weeks, (int)decimal.Ceiling(Math.Max(Pie.Oswin, Pie.Ilena) * 4));
            if (last <= 0) return;
            if (last > 1)
                Shift((Emperor, Neither, (last - 1) * .25m), (Princess, Neither, (last - 1) * .25m));
            Shift((Emperor, Neither, .25m), (Princess, Neither, .25m));
        }

        internal string Key(string id) => Profile.Shared && id is "draw" or "envoy" ? "visit" : id;

        internal int DrawGain(string role) =>
            Math.Min(Pie.Share(role) >= 6 ? 2 : 1, 4 - Gains.GetValueOrDefault(role));

        internal string Description(string viewer)
        {
            string result = Pie.Lead switch
            {
                Emperor => "市议会倾向御前。", Princess => "市议会倾向公主。",
                _ when Pie.Neutral > Math.Max(Pie.Oswin, Pie.Ilena) => "本城以中立意见居多。",
                _ => "城内没有一方独占上风，暂列中立。"
            };
            if (Visited) result += "御前代表已到访。";
            if (Profile.Name != Elm) return result;
            if (Events.Contains("kept")) return result + "白榆已收冬赈费用核对表。";
            if (Events.Contains("broken")) return result + "御前未能依期交来费用核对表。";
            return result + (start.CityPromise && viewer == Emperor ? "旧约所列费用核对表待送。" : "");
        }
    }

    private sealed partial class Board(ElmContestStart start)
    {
        private readonly Dictionary<string, Place> _towns = Profiles.ToDictionary(p => p.Name, p => new Place(p, start));
        private readonly Dictionary<string, int> _points = new()
        {
            [Emperor] = start.OswinPoints, [Princess] = start.IlenaPoints
        };
        private readonly List<ElmReceipt> _receipts = [];
        private bool _active = true, _office = start.IlenaHasOffice;
        private int _day;

        internal void Advance(int day)
        {
            if (day < _day) throw new ArgumentException("Orders are not chronological.");
            if (day == _day) return;
            Expire(day);
            Drift(day);
        }

        private void Drift(int day)
        {
            int weeks = day / 7 - _day / 7;
            if (_active && weeks > 0)
                foreach (var city in _towns.Values) city.Natural(weeks);
            _day = day;
        }

        internal ElmContestView View(string role)
        {
            var cities = Profiles.Select(p =>
            {
                var city = _towns[p.Name];
                return new ElmTown(p.Name, p.Interest, city.Pie.Lead, city.Description(role), city.Pie,
                    Moves(city, role), Talks(city, role), Reply(city, role)) { Trend = city.Trend };
            }).ToArray();
            var count = Tally(cities.Select(c => c.Pie));
            return new(_day, role, _points[role], count.Oswin, count.Ilena, count.Neutral,
                cities, [.. _receipts.Where(r => r.Role == role)])
            {
                Active = _active, IlenaHasOffice = _office, Pledges = Pledges(role)
            };
        }

        private ElmMove Choice(Place city, string role, string id, string label, int cost, string direction,
            string blocked = "")
        {
            int left = (int)Math.Max(0, city.Ready.GetValueOrDefault((role, city.Key(id))) - _day);
            string reason = !_active && id != "keep" ? "争夺已经结束。" : blocked.Length != 0 ? blocked :
                left > 0 ? $"还须等 {left} 日。" : _points[role] < cost ? "本轮预留的政治点不足。" : "";
            return new(id, label, cost, direction, reason.Length == 0, left, reason);
        }

        private ElmMove[] Moves(Place city, string role, bool preserveVisit = false)
        {
            var p = city.Profile;
            bool crown = role == Emperor;
            string own = NameOf(role);
            string unavailable = crown && city.Pie.Lead != Emperor ? "本地未倾向御前，议会不愿合办。" :
                !crown && !_office ? "已失中央主持权，不能再以原职办理。" :
                !crown && p.Name == Elm && !start.ElmDeferral ? "尚无有效的冬季缓征裁定。" :
                (p.Joint && city.Pie.Neutral == 0) || city.Pie.Share(role) == 100 ? "本项已无可争取的支持。" : "";
            string title = p.Name == Elm && !crown ? "确认仍有效的冬季缓征裁定" : p.Local;
            int prior = city.Requests.GetValueOrDefault(role);
            int fee = 6 + 2 * prior;
            if (prior > 0) title = "再次催请" + title;
            string next = city.CanPress ? $"下次催请 {fee + 2} 点，不改变既有答复。" : "";
            string limited = city.Pie.Share(role) <= 0 ? "本地已无可动用的支持。" :
                city.DrawGain(role) == 0 ? "本城本轮能调回的政治点已用尽。" :
                _points[role] > int.MaxValue - city.DrawGain(role) ? "政治点余额已达上限。" : "";
            string shared = p.Shared ? "来访与调回人手共用冷却。" : "";
            return
            [
                Choice(city, role, "envoy", crown ? "派御前代表来访" : "请旧识向市议会陈情", 4,
                    $"争取中立者转向{own}。冷却 7 日。" + shared,
                    city.Pie.Neutral == 0 && !preserveVisit ? "本城已无持中立意见者。" : ""),
                Choice(city, role, "local", title, fee, (p.Joint ? "使中立者转向双方。" :
                    $"争取中立者与{NameOf(Other(role))}的支持者转向{own}。") + "冷却 10 日。" + next, unavailable),
                Choice(city, role, "draw", "调回本方联络人手", 0,
                    $"使{own}的一部分支持者转为中立，收回至多 2 政治点，每城累计至多 4 点。冷却 7 日。" + shared, limited)
            ];
        }

        internal void Apply(ElmOrder order)
        {
            if (order.City == null || !_towns.TryGetValue(order.City, out var city))
                throw new ArgumentException("Unknown city.");
            string role = order.Role;
            if (order.PreserveVisit && (role != Emperor || order.Id != "envoy"))
                throw new ArgumentException("Only a documented imperial visit can be retained.");
            if (order.PriorAnswer.HasValue != order.PriorConditions.HasValue ||
                order.PriorAnswer.HasValue && (role != Emperor || order.Id is not ("ask" or "offer")))
                throw new ArgumentException("Only a documented imperial negotiation can retain its answer.");
            if (role == "System")
            {
                Event(city, order);
                return;
            }
            if (role is not (Emperor or Princess)) throw new ArgumentException("Unknown role.");
            if (order.Id is "ask" or "offer" or "pledge" or "keep")
            {
                Negotiate(city, order);
                return;
            }
            var move = Moves(city, role, order.PreserveVisit).SingleOrDefault(m => m.Id == order.Id);
            if (move is not { Available: true }) throw new ArgumentException(move?.Reason ?? "Unknown order.");
            _points[role] -= move.Cost;
            int gain = 0;
            string reply;
            switch (order.Id)
            {
                case "envoy":
                    if (role == Emperor) city.Visited = true;
                    reply = city.Pie.Neutral == 0 ? "御前代表依原令到访。没有中立意见可以争取，倾向未变。" :
                        role == Emperor ? "御前代表抵达，争取了中立意见。" : "旧识已代公主陈情，争取了中立意见。";
                    city.Shift((Neither, role, 8));
                    break;
                case "local":
                    if (city.CanPress) city.Requests[role] = city.Requests.GetValueOrDefault(role) + 1;
                    if (city.Profile.Joint) city.Joint(role, 5, 3);
                    else city.Shift((Other(role), role, 5), (Neither, role, 7));
                    reply = move.Label + "，已办。" + city.Trend + "。";
                    break;
                default:
                    int past = city.Gains.GetValueOrDefault(role);
                    gain = city.DrawGain(role);
                    city.Shift((role, Neither, 12));
                    city.Gains[role] = past + gain;
                    _points[role] = checked(_points[role] + gain);
                    reply = $"调回联络人手，收回 {gain} 政治点，部分支持转为中立。";
                    break;
            }
            city.Ready[(role, city.Key(move.Id))] = (long)_day + (move.Id == "local" ? 10 : 7);
            _receipts.Add(new(_day, role, order.City, order.Id, reply) { Cost = move.Cost, Gain = gain });
        }

        private void Event(Place city, ElmOrder order)
        {
            if (!_active || order.Seed != 0 || !city.Events.Add(order.Id))
                throw new ArgumentException("Invalid or repeated event.");
            switch (order.Id)
            {
                case "court":
                    city.Shift((Emperor, Neither, 2), (Princess, Neither, 2));
                    break;
                case "kept" when order.City == Elm && !city.Events.Contains("broken"):
                    city.Shift((Neither, Emperor, 5));
                    break;
                case "broken" when order.City == Elm && !city.Events.Contains("kept"):
                    city.Shift((Emperor, Neither, 5));
                    break;
                case "cabinet":
                    city.Joint(Emperor, 2, 2);
                    break;
                case "oswin" when !city.Events.Contains("ilena"):
                    city.Shift((Neither, Emperor, 5));
                    break;
                case "ilena" when !city.Events.Contains("oswin"):
                    city.Shift((Neither, Princess, 5));
                    break;
                case "stripped" when order.City == "洛维恩" && _office:
                    _office = false;
                    break;
                case "close" when order.City == "洛维恩":
                    _active = false;
                    break;
                default: throw new ArgumentException("Invalid city event.");
            }
        }
    }
}
