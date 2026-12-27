using Nolan.Core.Winter.Politics;

namespace Nolan.Core.Winter;

public static partial class WinterNegotiation
{
    private sealed partial class Session
    {
        private string Stage => _closed ? "交涉结卷" : Event != "" ? "须本人答复" :
            _direction != "" ? "最后磋商" : _settled ? "和解后的权力争夺" : _inspected != null ?
                "查验之后" : _accepted ? "法院已受理" : "两令俱达";

        private string DirectionName => _direction switch
        {
            "settle" => "按清单核销交卷争议",
            "record" => "保留分歧，分别登记",
            "compact" => "请地方共同见证移交",
            _ => ""
        };

        private void FinalChoices()
        {
            if (_inspected == null || _josef == "") return;
            string block = HasWork ? "仍有在办任务或已经签发的待生效命令。" :
                _day < 18 && Optional == PromiseStatus.Pending ? "已接下复核通知，先办理或等到查验日。" :
                (_oldDue != null && !_cityDelivered) || _pending.Count != 0 ? "先处理旧卷尚在期限内的地方承诺。" :
                _requested && !Lost && _confirmation?.Result != DivisionResult.Defeated ?
                    "先处理已由皇帝提出的罢免手续。" : "";
            void Decide(string direction)
            {
                _direction = direction;
                _finalAt = _day + 1;
                _cityClosed = true;
                Log($"选定「{DirectionName}」。地方争取收束，明日由本人答复。");
            }
            if (_settled && OriginalFiled)
                Add("settle", 4, "按清单核销交卷争议", "收件凭据已经齐全。锁定方向，另办最后一项答复。", () => Decide("settle"), block);
            Add("record", 4, "将各方意见分别登记", "原件、旧诺和未决事项按现状交接。选定后不能改走其他方向。", () => Decide("record"), block);
            if (_prior?.Settled != true && !_retired)
                Add("compact", 4, "请地方共同见证移交", "须御前 8 城。最后须有原件及交付信用，口头安排还需领先 2 城。", () => Decide("compact"),
                    block != "" ? block : Counts.Oswin < 8 ? "御前未达 8 城。" : "");
        }

        private void Finish()
        {
            _success = _direction switch
            {
                "settle" => _settled && OriginalFiled,
                "compact" => Counts.Oswin >= 8 && OriginalFiled && !Broken && (_last == "letter" || Margin >= 2),
                _ => true
            };
            _closed = true;
            Log($"{(_last == "meet" ? "亲见对案" : "信差回报")}。{DirectionName}" +
                (_success == true ? "，已经办结。" : "，未能办成。缺件、失约或未取得足够支持，所选方向不变。"));
            Log("兄妹政治决裂仍在。后续实权交接另案办理，本次演练不代签退位书。");
        }

        private string Pending => _sent == null ? _day < 15 ? "保管提议尚未送出" : "未送提议，不作答复" :
            _answered == null ? $"第 {_sent} 日送达，白榆待答" : $"白榆第 {_answered} 日{_answer}担保";
        private string Original => OriginalFiled ? $"{_recipient}已收原件" :
            _authorized != null || AlreadySettled ? "文书已备，档案官尚未交件" : "原件仍在档案官处";
        private string Promise => _broken ? "交卷失约" : _promised == null ? "未另约交付" :
            OriginalFiled ? "交卷承诺已履行" : $"第 {_promised} 日已承诺交卷";
        private string Notice => Optional switch
        {
            PromiseStatus.Pending => "复核通知待发",
            PromiseStatus.Broken => "复核通知误期",
            PromiseStatus.Kept => "复核通知已发",
            _ => "未另接差事"
        };

        private string Evidence => !Inquiry || _viewer == Role.Oswin ? "" :
            _referred ? "另案已经密呈，原件随卷。" :
            _proven ? "回单与原件相互印证，已查实另案交易。" :
            (Lost ? "既有材料已交还，原职权终止。" :
                (_papers.HasOriginal("receipt") ? "回单已收，只证明收款人。" : "未收回单。") +
                (_traced ? _papers.HasOriginal("contract") ? "约定原件已到。" : "查无约定原件。" : "未查私约。"));

        private NegotiationTab[] Tabs()
        {
            string Done(string id) => _completed.Contains(id) ? "备妥" : _jobs.Values.Any(w => w.Id == id) ? "在办" : "待办";
            string message = AlreadySettled ? $"沿用原卷的撤令和解。收件方为{_recipient}。" :
                _answered != null ? _source + "，只论保管。" : _sent != null ?
                    "奥斯温请白榆市议会担保保管。第 15 日按届时城市及异议答复。" :
                    "奥斯温可向白榆市议会送交保管清单。第 15 日答复，第 18 日查验。";
            string fund = _paid ? "冬赈运费 120 洛朗已付，承运人收讫。" : PaymentBlock != "" ? PaymentBlock :
                $"支用{Done("fund")}，调度{Done("dispatch")}，财政{Done("ledger")}，救济{Done("wagons")}。";
            string office = Lost ? "交接已生效，不能凭原职权调部。可转用个人联系或在任地方职务。" :
                _ordered != null ? $"第 {_ordered} 日已签，第 {_effective} 日才生效。已签决定不能靠反制撤销。" :
                _confirmation != null ? $"确认票 {_confirmation.Yes} 赞成，{_confirmation.No} 反对。" :
                _requested ? "皇帝已提出罢免。按本届相位条款办理，提出本身不构成免职。" :
                _viewer == Role.Oswin ? $"试排门槛 · 阶段{(_phase && !_retired ? "允许" : "不许")}，威望 {_prestige}（至少 70），" +
                    $"信任 {Confidence}（至多 30），最高依赖 {Reliance}（至多 10）。{(Gate == "" ? "四项须一直成立。" : Gate)}" :
                    "可查对面在办事项的进度。未收到的御前原件不能引用，公众也没有得到通告。";
            var price = Margin + (_delegation ? 2 : 0) - (_opposed ? 2 : 0);
            string final = _closed ? (_success == true ? "所定事项办妥。" : "未能办成。") +
                $"此前{(_paid ? "合办过冬赈" : "未合办冬赈")}，{(Broken ? "留有失约" : "无已记失约")}。退位、继位另办。" :
                _direction != "" ? "方向已经锁定，仍要核对最后条件。继续推进至下一件事。" :
                _inspected != null && _josef == "" ? "沿用原卷查验。第 14 日另有一次会谈，之后再定方向。" :
                _inspected != null ? "查验已经进行。选定一个方向，结束自由争取。此后仍须亲答，选中不保证办成。" :
                "第 18 日查验之后，按当时事实商议最后安排。没有全国倒计时。";
            return
            [
                new("调卷", AlreadySettled ? "按原文书交卷" : Pending,
                    $"{message}{Original}。{Promise}，{Notice}。" + (_opposed ? "伊蕾娜持异议。" : "")),
                new("冬赈", $"运费余额 {_budget:0.##}　·　现款 {_cash:0.##} 洛朗",
                    fund + (Evidence == "" ? "两边各办一项，财政和救济两部可并行准备。收益只记一次。" : Evidence)),
                new("职权", Authority, office),
                new("地方", $"白榆偏向{Elm}　·　全国御前净领先 {Margin:+0;-0;0}",
                    (_cityClosed ? "自由争取已经收束，旧答复和应履行的承诺照旧。" :
                    $"担保试排须御前 8 城且净议价至少 2。当前 {price:+0;-0;0}，联署加 2，异议减 2。") +
                    (_oldBroken ? "原卷已有失约。" : "") + (_pending.Count > 0 ? "尚有复核函待送。" : "")),
                new("收束", _direction == "" ? Stage : DirectionName, final)
            ];
        }

        internal NegotiationView View(NegotiationSave save)
        {
            var count = Counts;
            bool ilena = _viewer == Role.Ilena;
            return new(save, new(_closed, true, Lost, _paid, Broken, true, _settled, _direction), _day,
                Date.ToDateTime(TimeOnly.MinValue).AddMinutes(Minute % 1440), _viewer, Event, Stage, Authority,
                [.. Available().Select(c => c.Move)], [.. Tasks()], Tabs(), [.. _history])
            {
                Oswin = count.Oswin, Ilena = count.Ilena, ElmLead = Elm, Points = ilena ? _other : _points,
                Cash = _cash, Budget = _budget, PrimaryDays = _primary, SecondaryDays = _secondary,
                Sent = _sent, Answered = _answered, Answer = _answer, AnswerSource = _source, Promised = _promised,
                Signed = _authorized, Delivered = _delivered, Inspected = _inspected, OriginalBroken = _broken,
                Optional = Optional?.ToString() ?? "", WithdrawalSigned = _ordered, WithdrawalDue = _effective,
                WithdrawalWork = _withdrawal, Prestige = _prestige, Dependence = Reliance, Trust = Confidence,
                PhaseAllows = _phase && !_retired, CanChair = Chair, HasReceipt = ilena && _papers.HasOriginal("receipt"),
                Proven = ilena && _proven, Referred = ilena && _referred, Disagreed = _opposed, Josef = _josef,
                Direction = _direction, Success = _success
            };
        }
    }
}
