using Nolan.Core.Chance;

namespace Nolan.Core.Winter.Politics;

public static partial class ElmContest
{
    // 本城对本方诉求书的联署，可以与另一方的其他联署并存。绝不充当调卷表态、帝国议员票或拨款。
    private sealed partial class Board
    {
        private const string Terms = "将已签妥的本城诉求复核函送达市议会。";
        private const string Breach = "逾期本方部分支持转为中立。";
        private const int TermDays = 7;
        private static readonly DateOnly FirstDay = new(1035, 11, 6);
        private static readonly ChanceScale Scale = new([new(0, "把握不大"), new(40, "难以预料"), new(65, "颇有把握")]);
        private static int Since(DateOnly date) => date.DayNumber - FirstDay.DayNumber;
        private sealed record Answer(string Role, string City, int Day, string Method, int Circumstances,
            bool Agreed, bool WithDissent);
        private readonly Dictionary<string, Answer> _answers = [];
        private PoliticalPromises _promises = new();

        private static string Matter(Place city, string role) => $"statement-{role}-{city.Profile.Name}";

        // 只有实际改变了本地条件的重大事件才打开新一轮。市情漂移、超时和改变种子均不算新条件。
        private static int Circumstances(Place city) => (city.Events.Contains("court") ? 1 : 0)
            | (city.Events.Contains("cabinet") ? 2 : 0) | (city.Events.Contains("kept") ? 4 : 0)
            | (city.Events.Contains("broken") ? 8 : 0);

        private static (decimal Chance, string Reason) Prospects(Place city, string role, bool dissent)
        {
            bool local = city.Pie.Lead == role;
            bool contrary = city.Pie.Lead == Other(role);
            int basis = local ? 55 : contrary ? 25 : 40;
            string cause = local ? "本地倾向本方" : contrary ? "本地倾向另一方" : "本地暂列中立";
            if (city.Events.Contains("court")) { basis += 8; cause += "，法院已受理"; }
            if (city.Events.Contains("cabinet")) { basis += 6; cause += "，双方已经会商"; }
            if (role == Emperor && city.Events.Contains("kept")) { basis += 8; cause += "，核对表已送达"; }
            if (role == Emperor && city.Events.Contains("broken")) { basis -= 10; cause += "，旧诺失约"; }
            if (dissent) { basis += 18; cause += "，允许附列异议"; }
            decimal chance = Math.Clamp(basis, 5, 95);
            return (chance, $"{cause}，{Scale.Preview(chance).Text}。");
        }

        private ElmMove[] Talks(Place city, string role)
        {
            string key = Matter(city, role);
            var answer = _answers.GetValueOrDefault(key);
            var promise = _promises.Items.GetValueOrDefault(key);
            string settled = answer?.Agreed == true ? "市议会已同意本案联署，原答复有效。" : "";
            string condition = role == Princess && !_office ? "已失中央主持权，不能新签官方复核函。" :
                city.Profile.Name == "铎林" && !city.Events.Contains("court") ? "铎林须先收到法院受理消息。" : "";

            ElmMove Persuade(string id, bool dissent)
            {
                bool repeat = answer?.Method == id && answer.Circumstances == Circumstances(city);
                string blocked = settled.Length != 0 ? settled :
                    dissent && answer == null ? "尚未就原文征询市议会。" :
                    !dissent && answer?.WithDissent == true ? "已准许附列异议，不能撤回让步再问。" : "";
                var (_, reason) = Prospects(city, role, dissent);
                return Choice(city, role, id, dissent ? "准附市方异议，再请联署" : "请市议会联署本方诉求书",
                    repeat ? 0 : dissent ? 3 : 2,
                    repeat ? "同一条件已有答复，只查原件。" : reason + "成功可争取中立者。冷却 3 日。", blocked);
            }

            return
            [
                Persuade("ask", false), Persuade("offer", true),
                Choice(city, role, "pledge", "以正式复核函换取联署", 5,
                    $"市方同意本案联署，可争取中立者。限第 {_day + (long)TermDays} 日结束前{Terms}{Breach}",
                    settled.Length != 0 ? settled : condition),
                Choice(city, role, "keep", "送交已签的复核函", 0,
                    promise == null ? Terms : $"第 {Since(promise.Terms.Deadline)} 日结束前{Terms}",
                    promise?.Status switch
                    {
                        PromiseStatus.Pending => "", PromiseStatus.Kept => "已收讫。",
                        PromiseStatus.Broken => "期限已过，已记失约。", _ => "没有待送的复核函。"
                    })
            ];
        }

        private void Negotiate(Place city, ElmOrder order)
        {
            var move = Talks(city, order.Role).Single(m => m.Id == order.Id);
            if (!move.Available) throw new ArgumentException(move.Reason);
            string key = Matter(city, order.Role);
            var before = _answers.GetValueOrDefault(key);
            _points[order.Role] -= move.Cost;
            bool confirmed;
            string text;
            if (move.Id == "keep")
            {
                _promises = _promises.RecordExecution(key, PromiseTarget.IssueReview, FirstDay.AddDays(_day));
                confirmed = true;
                text = "信差交出复核函，市议会已收讫，原联署照旧。";
            }
            else if (move.Cost == 0)
            {
                confirmed = before!.Agreed;
                text = $"沿用第 {before.Day} 日的答复。市方未同意联署，本次未收费。";
            }
            else
            {
                bool dissent = move.Id == "offer" || before?.WithDissent == true;
                if (move.Id == "pledge")
                {
                    var issued = FirstDay.AddDays(_day);
                    _promises = _promises.Accept(new(key, order.City + "市议会", Terms, key,
                        PromiseTarget.IssueReview, issued.AddDays(TermDays), Breach, 2), issued);
                    confirmed = true;
                }
                else if (order.PriorAnswer is bool prior && order.PriorConditions == Circumstances(city))
                {
                    // 同条件的原篇答复已经送达。本次另选的地方行动不负责再次掷骰。
                    confirmed = prior;
                }
                else
                {
                    var (chance, _) = Prospects(city, order.Role, dissent);
                    var draw = new ChanceSession(order.Seed);
                    draw.TryResolve(new(key, $"{move.Id}-{Circumstances(city)}"), chance, out var result);
                    confirmed = result.Succeeded;
                }
                _answers[key] = new(order.Role, order.City, _day, move.Id, Circumstances(city), confirmed, dissent);
                if (confirmed) city.Shift((Neither, order.Role, 3));
                text = Reply(city, order.Role);
            }
            if (move.Id is "ask" or "offer") city.Ready[(order.Role, move.Id)] = (long)_day + 3;
            _receipts.Add(new(_day, order.Role, order.City, move.Id, text)
            {
                Cost = move.Cost, Agreed = confirmed,
                Conditions = move.Id is "ask" or "offer" ? Circumstances(city) : null
            });
        }

        private string Reply(Place city, string role)
        {
            string key = Matter(city, role);
            if (!_answers.TryGetValue(key, out var answer)) return "";
            string terms = answer.WithDissent ? "，准附市方异议" : "";
            string approval = answer.Agreed ? "同意" : "未同意";
            string line = $"第 {answer.Day} 日，{answer.City}市议会{approval}联署{NameOf(role)}的本城诉求书{terms}。";
            if (!_promises.Items.TryGetValue(key, out var p)) return line;
            return line + (p.Status switch
            {
                PromiseStatus.Kept => $"复核函已于第 {Since(p.Decided!.Value)} 日送达。",
                PromiseStatus.Broken => $"第 {Since(p.Terms.Deadline)} 日届满未送达，已失约，部分支持转为中立。",
                _ => $"{NameOf(role)}须于第 {Since(p.Terms.Deadline)} 日结束前{Terms}{Breach}"
            });
        }

        private ElmPledge[] Pledges(string role)
        {
            if (_promises.Items.Count == 0) return [];
            var warnings = _promises.DueSoon(FirstDay.AddDays(_day));
            return [.. _promises.Items.Values.Where(p => _answers[p.Terms.Id].Role == role)
                .OrderBy(p => p.Terms.Deadline).ThenBy(p => p.Terms.Id, StringComparer.Ordinal)
                .Select(p => new ElmPledge(_answers[p.Terms.Id].City, role, p.Terms.Text, Since(p.Accepted),
                    Since(p.Terms.Deadline), p.Status switch
                    {
                        PromiseStatus.Kept => "kept", PromiseStatus.Broken => "broken", _ => "pending"
                    }, p.Decided.HasValue ? Since(p.Decided.Value) : null, warnings.Contains(p), p.Terms.Consequences))];
        }

        // 截止日内仍可派信差。跨入次日才记失约，并先于次日漂移和当日调令结算。
        private void Expire(int day)
        {
            var expired = _promises.Items.Values.Where(p => p.Status == PromiseStatus.Pending &&
                    Since(p.Terms.Deadline) < day).OrderBy(p => p.Terms.Deadline)
                .ThenBy(p => p.Terms.Id, StringComparer.Ordinal).GroupBy(p => p.Terms.Deadline);
            foreach (var due in expired)
            {
                Drift(Since(due.Key));
                _promises = _promises.CloseDay(due.Key);
                foreach (var p in due)
                {
                    var answer = _answers[p.Terms.Id];
                    var city = _towns[answer.City];
                    city.Shift((answer.Role, Neither, 8));
                    _receipts.Add(new(_day + 1, answer.Role, answer.City, "broken", Reply(city, answer.Role)));
                }
            }
        }
    }
}
