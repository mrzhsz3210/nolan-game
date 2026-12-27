using Nolan.Core.Winter.Politics;

namespace Nolan.Core.Winter.Office;

internal sealed partial class RivalReplay(ElmRivalInput input)
{
    private const string Crown = "Oswin", Princess = "Ilena", SystemEvent = "System";
    private readonly List<ElmOrder> _orders = [];
    private readonly List<string> _history = [], _substitutions = [], _papers = [];
    private readonly Role _viewer = input.Original == null ? Role.Oswin : Role.Ilena;
    private int _round;
    private bool Replaying => _viewer == Role.Ilena;
    private ElmContestView At(int day, string role) => ElmContest.Read(day, role, _orders, input.Start);

    private static void Validate(RivalStep[] steps, int last)
    {
        int before = 0;
        foreach (var step in steps)
        {
            if (step == null || string.IsNullOrWhiteSpace(step.Id) || step.Day < before || step.Day > last)
                throw new ArgumentException("行动缺少编号、日期倒置或晚于当前日。", nameof(steps));
            before = step.Day;
        }
    }

    private static ElmOrder Instruction(RivalStep step, string role)
    {
        var parts = step.Id.Split(':');
        if (parts.Length != 2) throw new ArgumentException("城名与行动须分别指定。", nameof(step));
        return new(step.Day, role, parts[0], parts[1], step.Seed);
    }

    private static ElmMove? Find(ElmContestView board, ElmOrder order)
    {
        var town = board.Cities.SingleOrDefault(c => c.Name == order.City);
        return town?.Moves.Concat(town.Talks).SingleOrDefault(m => m.Id == order.Id);
    }

    // 对方普通回单、未公开的交涉及未到日期的命令不进入本篇。代表到访和地方公开办理可以看见。
    private void Issue(ElmOrder order, ElmMove move)
    {
        if (!move.Available) throw new ArgumentException(move.Reason, nameof(order));
        _orders.Add(order);
        if (order.Role == _viewer.ToString())
            _history.Add($"第 {order.Day} 日 · {order.City}　{move.Label}");
        else if (order.Id is "envoy" or "local")
        {
            string actor = order.Role == Crown ? "御前" : "公主";
            string text = order.Id == "envoy" ? order.Role == Crown ? "御前代表抵达" : "公主托旧识陈情" :
                $"{actor} · {move.Label}";
            _history.Add($"第 {order.Day} 日 · {order.City}　{text}");
        }
    }

    private static int FirstTerm(RivalStep[] actions)
    {
        int index = Array.FindIndex(actions, s => !s.Id.Contains(':'));
        return index < 0 ? actions.Length : index;
    }

    private int EndOfContest(RivalStep[] steps, int limit)
    {
        if (!input.Closing) return limit;
        while (limit > 0 && steps[limit - 1].Day == input.Day &&
               steps[limit - 1].Id.EndsWith(":keep", StringComparison.Ordinal))
            limit--;
        return limit;
    }

    private void Deliver(ElmOrder order, bool courier)
    {
        var move = Find(At(input.Day, order.Role), order);
        if (move is not { Id: "keep", Available: true, Cost: 0 })
            throw new ArgumentException("本市没有仍可递送的已签函件。");
        Issue(order, move);
        if (order.Role == _viewer.ToString())
            _papers.Add($"第 {input.Day} 日 · {order.City}　{(courier ? "信差已代送" : "已递送")}复核函");
    }

    private void Courier(string role)
    {
        foreach (var city in At(input.Day, role).Cities)
            if (city.Talks.Any(m => m.Id == "keep" && m.Available))
                Deliver(new(input.Day, role, city.Name, "keep"), true);
    }

    private readonly record struct Commitment(ElmReceipt Receipt, long Reserve);

    // 仅核对原卷实做的行动，包括零费用的查旧答。自动违约记录没有对应调令。
    // 逆序推算下一项行动前须有的余额，只把当时已经调回的人手折作此后能用的政治点。
    private Commitment[] Obligations(ElmOrder[] crown)
    {
        if (_prior == null) return [];
        var receipts = _prior.Board.Receipts.Where(r => r.Id != "broken").ToArray();
        int count = input.OriginalEvents != null ? crown.Length : crown.TakeWhile(o => o.Day <= input.Day).Count();
        if (receipts.Length < count) throw new ArgumentException("御前原卷缺少已办回单。");
        var required = new Commitment[count];
        long reserve = _prior.Paid;
        for (int i = count - 1; i >= 0; i--)
        {
            var receipt = receipts[i];
            var order = crown[i];
            if (receipt.Day != order.Day || receipt.City != order.City || receipt.Id != order.Id || receipt.Role != Crown)
                throw new ArgumentException("御前回单与原行动不符。");
            required[i] = new(receipt, reserve);
            reserve = Math.Max(0, reserve + receipt.Cost - receipt.Gain);
        }
        return required;
    }

    // 先收剧情回执，再由当篇系统一方办事，最后处理玩家新指令。
    // 公主当天的自动行动在御前新指令之前已经发生，不能因玩家再下一令而重选。
    private void Contest(ElmOrder[] crown, ElmOrder[] princess, ElmOrder[] events)
    {
        int e = 0, o = 0, i = 0;
        var obligations = Obligations(crown);
        long next = Replaying ? long.MaxValue : 1;
        while (true)
        {
            long moment = Math.Min(next, Math.Min(e < events.Length ? events[e].Day : long.MaxValue,
                Math.Min(o < crown.Length ? crown[o].Day : long.MaxValue,
                    i < princess.Length ? princess[i].Day : long.MaxValue)));
            if (moment > input.Day) return;
            int day = (int)moment;
            while (e < events.Length && events[e].Day == day) _orders.Add(events[e++]);
            if (next == moment)
            {
                bool affordable = PrincessInitiative(day);
                next = affordable ? next + (input.Style switch { 0 => 12, 1 => 7, _ => 3 }) : long.MaxValue;
            }
            while (o < crown.Length && crown[o].Day == day)
            {
                var order = crown[o++];
                var board = At(day, Crown);
                var move = Find(board, order) ?? throw new ArgumentException("御前行动不存在。");
                if (!Replaying) { Issue(order, move); continue; }
                _round++;
                var (receipt, reserve) = obligations[o - 1];
                if (order.Id == "draw" && ReplaceRecall(order, board, receipt, reserve)) continue;
                if (order.Id is "ask" or "offer")
                    order = order with { PriorAnswer = receipt.Agreed, PriorConditions = receipt.Conditions };
                bool affordable = move.Cost == 0 || board.Points >= move.Cost + reserve;
                if (_shortfall != null) affordable = board.Points >= move.Cost;
                if (move.Available && affordable) Issue(order, move);
                else if (order.Id == "envoy" && move.Cooldown == 0 && affordable)
                {
                    // 原篇的整段前缀已经核验。有代表抵达而此时已无中立者时，仍承担原费，不凭空增加支持。
                    Issue(order with { PreserveVisit = true }, move with { Available = true });
                }
                else
                {
                    bool changed = Substitute(order, board, crown.AsSpan(o), _shortfall != null ? 0 : reserve);
                    if (!changed && _shortfall != null && !affordable) _missedOrder ??= order;
                }
            }
            while (i < princess.Length && princess[i].Day == day)
            {
                var order = princess[i++];
                Issue(order, Find(At(day, Princess), order) ?? throw new ArgumentException("本案没有这项城市行动。"));
            }
        }
    }

    public ElmRivalView Play(RivalStep[] actions)
    {
        if (input.Day < 0 || input.Style is < 0 or > 2 || input.OriginalStyle is < 0 or > 2)
            throw new ArgumentOutOfRangeException(nameof(input));
        Validate(actions, input.Day);
        var events = input.Events ?? [];
        int previous = 0;
        foreach (var item in events)
        {
            if (item == null || item.Role != SystemEvent || item.Day < previous || item.Day > input.Day || item.Id == "close")
                throw new ArgumentException("只接收已发生且有序的外部事件。危机结束另按关卷时刻办理。");
            previous = item.Day;
        }

        var original = input.Original;
        if (input.OriginalEvents is { } archived &&
            (original == null || !archived.TakeWhile(o => o != null && o.Day <= input.Day).SequenceEqual(events)))
            throw new ArgumentException("御前原卷与本日以前的剧情回执不符。");
        if (original != null)
        {
            Validate(original, int.MaxValue);
            if (original.Length == 0 || original[^1].Id is not ("terms" or "ask") ||
                FirstTerm(original) != original.Length - 1 ||
                (input.Closing ? original[^1].Day != input.Day : original[^1].Day < input.Day))
                throw new ArgumentException("须沿用御前原卷的要求、日期和签约经过。");
        }
        int firstTerm = FirstTerm(actions);
        if (firstTerm < actions.Length && (!input.Closing ||
            actions.Skip(firstTerm).Any(step => step.Day != input.Day || step.Seed != 0)))
            throw new ArgumentException("交接答复须在原定谈判时点办理。");
        int ownEnd = EndOfContest(actions, firstTerm);
        int oldEnd = original == null ? 0 : EndOfContest(original, original.Length - 1);
        var own = actions.Take(ownEnd).Select(step => Instruction(step, _viewer.ToString())).ToArray();
        var crown = original == null ? own : original.Take(oldEnd).Select(step => Instruction(step, Crown)).ToArray();
        if (input.SealDelivered) _papers.Add("御前封存令已送达 · 保留送达事实");
        if (original != null)
        {
            // 封卷只供查实行动、回单与应留费用。当前篇的地图、答复和当日动作只能从今日以前重新取得。
            var before = input with { Original = null, OriginalEvents = null, Style = input.OriginalStyle ?? input.Style };
            if (input.OriginalEvents is { } oldEvents)
                before = before with { Day = original[^1].Day, Closing = true, Events = oldEvents };
            _prior = new RivalReplay(before).Play(before.Closing ? original :
                original.SkipLast(1).TakeWhile(o => o.Day <= input.Day).ToArray());
        }
        Contest(crown, Replaying ? own : [], events);

        if (input.Closing)
        {
            _orders.Add(new(input.Day, SystemEvent, "洛维恩", "close"));
            if (original != null)
                foreach (var kept in original.AsSpan(oldEnd, original.Length - oldEnd - 1))
                {
                    var letter = Instruction(kept, Crown);
                    if (_missedOrder != null && Find(At(input.Day, Crown), letter)?.Available != true) continue;
                    Deliver(letter, false);
                }
            foreach (var kept in actions.AsSpan(ownEnd, firstTerm - ownEnd))
                Deliver(Instruction(kept, _viewer.ToString()), false);
        }
        var palace = At(input.Day, Crown);
        var office = At(input.Day, Princess);
        return Negotiate(palace, office, actions.AsSpan(firstTerm));
    }
}
