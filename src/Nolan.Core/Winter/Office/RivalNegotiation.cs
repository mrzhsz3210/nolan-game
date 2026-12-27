using Nolan.Core.Winter.Politics;

namespace Nolan.Core.Winter.Office;

internal sealed partial class RivalReplay
{
    private const string Request = "交接后沿用邮运核账制度，新君的法定权力照旧。";
    private ElmRivalView? _prior;
    private readonly List<string> _review = [];
    private string _stage = "contest", _agreement = "", _change = "";
    private bool _declined, _forked;
    private int _paid;
    private bool OldSignature => _prior?.Signed == true;
    private bool Compatible => !_forked || _agreement.Length != 0 || !OldSignature;

    private int Price(ElmContestView court) => OldSignature ? _prior!.Paid :
        court.Oswin > court.Ilena ? 1 : court.Oswin == court.Ilena ? 2 : 3;

    private bool Joint(ElmContestView office)
    {
        string elm = office.Cities.Single(c => c.Name == "白榆").Lead;
        if (elm == Princess || office.Ilena > office.Oswin) return true;
        if (input.Style == 0 && elm == "Neutral") return true;
        return input.Style < 2 && office.Ilena == office.Oswin;
    }

    private string Condition => input.Style switch
    {
        0 => "若白榆不倾向御前或全国城数不落后",
        2 => "若白榆支持公主或全国城数领先",
        _ => "若白榆支持公主或全国城数不落后"
    };

    private IEnumerable<ReformChoice> Options(ElmContestView court, ElmContestView office)
    {
        if (_stage == "closed") yield break;
        if (_stage == "review")
        {
            if (_change == "funds")
            {
                yield return new("restore", "退出本次改选，返回御前原卷");
                yield return new("branch", "从原调令失去前提处另开历史");
                yield break;
            }
            yield return new("keep", "沿用原协议，保留本次各城应对");
            yield return new("branch", "保留原卷，从签约前另开历史");
            yield break;
        }
        var board = Replaying ? office : court;
        foreach (var town in board.Cities)
            foreach (var move in town.Moves.Concat(town.Talks))
                if (move.Available && (_stage == "contest" || move.Id == "keep"))
                    yield return new(town.Name + ":" + move.Id, town.Name + " · " + move.Label);
        int price = Price(court);
        if (_stage == "terms")
        {
            if (court.Points >= price) yield return new("terms", $"双方签署，御前付 {price} 点");
            yield return new("ask", "只提出要求，暂不签约");
        }
        else if (_stage == "reply")
        {
            if (court.Points >= price) yield return new("accept", OldSignature ? "沿用已签的邮运核账协议" : "接受御前原要求，双方签署");
            if (!_declined) yield return new("counter", "保留制度，改由白榆共同核账");
            yield return new("refuse", "拒绝这一条件，不签字");
        }
    }

    private void Conclude(string agreement, int price)
    {
        _agreement = agreement;
        _paid = agreement switch { "terms" => price, "counter" => 1, _ => 0 };
        _stage = "closed";
        if (_paid != 0)
        {
            string terms = agreement == "terms" ? "沿用邮运核账制度，御前派员复核" : "沿用邮运核账制度，白榆派员共同复核";
            _papers.Add($"第 {input.Day} 日 · 双方签署　{terms}。御前当日实付 {_paid} 政治点。");
        }
        else _papers.Add($"第 {input.Day} 日 · {(Replaying ? "伊蕾娜未签字" : "御前只提出要求")}，未生协议义务。");
    }

    private void Review(string proposed)
    {
        _stage = "review";
        _change = proposed;
        _review.Add($"第 {input.Day} 日签署前分歧。原卷保留旧条款和御前实付的 {_prior!.Paid} 点。");
        _review.Add(proposed == "counter"
            ? "改案仍保留邮运核账制度。复核改由白榆协办，只付新案的一点。原交接所需的条件仍在。"
            : "拒签后不再派员，没有该项协议支出。旧交接缺少约定的制度保证，须另行办理。");
        _review.Add(proposed == "refuse" && input.Personal
            ? "仅奥斯温原先亲自完成的退位经过须复核。系统续办不能替他补领。"
            : "已有的相容经历保留，系统不补授本人经历。");
        _review.Add("伊蕾娜继续处理本篇。卡拉、塞莉斯汀和玛蒂尔德的前提未变。");
    }

    private void Respond(string id, ElmContestView court, ElmContestView office)
    {
        int price = Price(court);
        switch (id)
        {
            case "ask": Conclude("", price); break;
            case "terms" or "accept": Conclude("terms", price); break;
            case "keep":
                _review.Clear();
                Conclude("terms", price);
                break;
            case "counter" when !Joint(office) || court.Points < 1:
                _declined = true;
                break;
            case "counter" or "refuse" when OldSignature:
                Review(id);
                break;
            case "counter" or "refuse":
                Conclude(id == "counter" ? id : "", price);
                break;
            case "branch":
                _forked = true;
                string revised = _change switch
                {
                    "funds" when OldSignature && court.Points >= price => "terms",
                    "counter" => "counter",
                    _ => ""
                };
                Conclude(revised, price);
                break;
            default: throw new ArgumentException("没有这项交接答复。");
        }
    }

    private (string, string) Describe(ElmContestView court, ElmContestView office)
    {
        return _stage switch
        {
            "contest" when Replaying => ("伊蕾娜 · 再到白榆", "御前依原日程行事。你可以改变争取城市的办法。以前由系统代你处理的行动不会再给一次收益。"),
            "contest" => ("奥斯温 · 二十城", "公主也在争取地方。双方各用自己的政治点，市议会出具的回函单独记载。"),
            "terms" => ("奥斯温 · 待签的条件", Request +
                $"按城数形势，签约后由御前派员，立即支出 {Price(court)} 政治点。" +
                (court.Points < Price(court) ? "现余点数不足，只能先交要求。" : "也可以先留下御前要求。")),
            "reply" when _declined => ("御前仍坚持原条件", (court.Points < 1 ? "御前点数不足以安排共同复核。" :
                "伊蕾娜争取的支持还不够，御前不肯改派协办人。") + Request),
            "reply" => ("伊蕾娜 · 协议上的名字", Request +
                (OldSignature ? "原卷上两人均已签名。改动既成协议须先复核。" : "御前只有要求，尚未谈定。") +
                (court.Points < 1 ? "御前没有余款安排共同复核。" :
                    Joint(office) ? "凭现有支持，可以争取白榆协办，御前付一点。" : Condition + "，可争取协办。")),
            "review" when _change == "funds" => ("原调令缺了人手", $"第 {_shortfall!.Day} 日的应对使原卷的办事费用失去来源。若要保留全部原件，请退回原卷。若确认改选，另开后以本次实际办理为准。"),
            "review" => ("原卷已经签过字", _change == "counter" ?
                "复核改由白榆参与，旧交接的制度条件仍成立。确认后从签约前分卷，保留原件和相容经历。" :
                "拒绝后旧交接所据的制度条件失效。确认后从签约前分卷，其他人物无须重来。可以仍按原约签署。"),
            _ => ("交接条件入卷", (_paid == 0 ? "未签协议，不从旧卷带入费用。" :
                $"核账制度保留，御前支出 {_paid} 点。") +
                (office.IlenaHasOffice ? "伊蕾娜的行政职权照旧。" : "伊蕾娜先前的失权仍然有效。") +
                "两令冲突后的决裂不因协商撤销。实际交接仍须依法办理。")
        };
    }

    private ElmRivalView Negotiate(ElmContestView court, ElmContestView office, ReadOnlySpan<RivalStep> steps)
    {
        if (input.Closing)
        {
            _stage = Replaying ? "reply" : "terms";
            if (Replaying) _papers.Add($"第 {input.Day} 日 · 御前要求　{Request}");
            if (Replaying) MissingFunds(court);
        }
        foreach (var step in steps)
        {
            var choice = Options(court, office).SingleOrDefault(q => q.Id == step.Id) ??
                throw new ArgumentException("这一步不属于当前的交接条件。", nameof(steps));
            if (choice.Id == "restore")
            {
                if (steps.Length != 1) throw new ArgumentException("返回原卷后不能继续改选。");
                return _prior!;
            }
            // 反条件未谈妥时还在等答复。每次沿用正常交件校验，送过的信不能再交一次。
            if (choice.Id.Contains(':'))
            {
                Deliver(Instruction(step, _viewer.ToString()), false);
                court = At(input.Day, Crown);
                office = At(input.Day, Princess);
                continue;
            }
            _history.Add($"第 {step.Day} 日 · {choice.Label}");
            Respond(choice.Id, court, office);
        }
        if (_stage == "closed")
        {
            Courier(Crown);
            Courier(Princess);
            court = At(input.Day, Crown);
            office = At(input.Day, Princess);
        }
        if (_paid > court.Points) throw new InvalidOperationException("御前未预留足够的签约费用。");
        var (title, detail) = Describe(court, office);
        return new()
        {
            Viewer = _viewer, Round = _round, Title = title, Detail = detail, Stage = _stage,
            Choices = [.. Options(court, office)], History = [.. _history], Papers = [.. _papers],
            Review = [.. _review], Substitutions = [.. _substitutions], Paid = _paid,
            Board = Replaying ? office : court with { Points = court.Points - _paid },
            OswinSpent = input.Start.OswinPoints - court.Points + _paid,
            IlenaSpent = input.Start.IlenaPoints - office.Points,
            Agreement = _agreement, SignedDay = _paid > 0 ? input.Day : null,
            ForkDay = _forked ? _change == "funds" ? _shortfall!.Day : input.Day : null, Personal = input.Personal,
            MustRestoreOriginal = _stage == "review" && _change == "funds",
            Compatible = Compatible, MustReplay = !Compatible && input.Personal
        };
    }
}
