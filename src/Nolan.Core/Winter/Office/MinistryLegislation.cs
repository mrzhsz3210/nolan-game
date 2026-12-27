using static Nolan.Core.Winter.Office.ChancellorTrialData;

namespace Nolan.Core.Winter.Office;

internal sealed partial class MinistryExperiment
{
    private void Draft(BillKind kind, bool managed, bool filed = false)
    {
        _bill = new(Office, kind);
        Require(_bill.FileNeeds(managed) && _bill.Prepare(true) && Calendar.Open());
        if (filed) Require(_bill.Submit(Office.Route(kind)));
    }

    private void Legislation()
    {
        switch (Page)
        {
            case "agenda":
                Show("常会只剩三点", $"两件依法重审的旧案各先用一点。本月五点还剩 {Calendar.Remaining} 点。御前请增购燃煤，冬赈草案也已正式收件，均占两点。书记员摊开簿子。「您若找得出第六格，倒请指给我看。」");
                Offer("council", "加开中央政务会议会商", "compete",
                    () => Require(Office.Court.Cabinet.Convene(Sitting.Council, Office.Court.Desk.Chair)));
                Offer("direct", "直接到中央议会交涉", "compete");
                break;
            case "compete":
                Show("两份公函", (Office.Court.Cabinet.Sittings.Count > 0
                    ? "政务会议听完两部意见。中央议会的空格没变。" : "两案在同一张议程上。") +
                    $"还剩 {Calendar.Remaining} 点。可依法争取优先，或请御前将燃煤案延后。前篇已定的票和承诺不得重写。");
                Offer("crown", "先排御前案", "crowded", () => Require(Calendar.ScheduleCrown() && !_bill.Schedule()));
                Finish("priority", "用两点交涉，争取优先", "议长同意调整次序", () =>
                {
                    Require(Calendar.Negotiate(true) && !Calendar.ScheduleCrown() && _bill.Schedule() && !Calendar.ScheduleCrown());
                    return $"冬赈先排。常会还剩 {Calendar.Remaining} 点，燃煤案须另找会期。政治点数余 {Office.Court.Desk.PoliticalPoints}。取得议程仍须表决。";
                });
                Finish("accept", "提出延期，御前接受", "燃煤案另候会期", () =>
                {
                    Require(Calendar.Petition(CourtAction.Defer, true) && !Calendar.ScheduleCrown() && _bill.Schedule());
                    return $"御前接受延期，冬赈进入常会。还剩 {Calendar.Remaining} 点。没有用政府的名义替皇帝撤案。";
                });
                Offer("refuse", "提出延期，御前拒绝", "crowded", () =>
                    Require(Calendar.Petition(CourtAction.Defer, false) && Calendar.ScheduleCrown() && !_bill.Schedule()));
                break;
            case "crowded":
                Show("放不下的第二件", $"燃煤案进入常会，只余 {Calendar.Remaining} 点。「还要今日议？」议长把怀表扣上。「那就把诸位请回来。」试案可另花四点政治点数召临时会。");
                Finish("temporary", "花四点另开临时会", "同一天的两场会", () =>
                {
                    Require(_bill.Schedule(true));
                    return $"冬赈取得临时会席位。常会仍余 {Calendar.Remaining} 点，政治点数余 {Office.Court.Desk.PoliticalPoints}。两案各自等候表决。";
                });
                Finish("wait", "保留草案，等下次常会", "一张未排期的收条", () =>
                    "收件日期照旧。冬赈没有在这次常会开议，市库也未因此取得新款。先前的承诺仍按原期限核对。");
                break;
            case "bill":
                Show("先看各部送来的数目", "救济部列二百户，财政部列每户十洛朗。还有两份草案，一份只要求公示核查日期，一份拟在全国重订赈务。即使完全托管，也要由有权一方提出，议会开会表决。");
                Offer("relief", "完全托管，核编追加两千洛朗", "draft", () => Draft(BillKind.Treasury, true));
                Offer("ordinary", "亲自核编公示日期普通法案", "draft", () => Draft(BillKind.Ordinary, false));
                Offer("reform", "亲自核编指定重大改革", "draft", () => Draft(BillKind.DesignatedReform, false));
                Finish("constitution", "将设相修宪附在普通议案里", "退回另办", () =>
                {
                    Require(Office.Route(BillKind.Constitution) == Filing.None);
                    return "设相修宪有独立程序。即使政府主导内政，也不能在一场常会里省去中央特别审议、十四城批准和国玺。";
                });
                break;
            case "draft":
                var by = Office.Route(_bill.Kind);
                Show("草案装订完毕", (_bill.Managed ? "托管已代编账目，追加案仍待提请。" : "各部需求核对完毕。") +
                    $"生效拨款 {_bill.Authorized} 洛朗。" + (by switch
                    {
                        Filing.Crown => "本案须经御前提出。",
                        Filing.ByLeave => "这项重大改革须先获御前许可，才可以政府名义送审。",
                        _ => "可由政府直接提出。"
                    }));
                Offer("submit", by switch
                {
                    Filing.Crown => "汇总意见，经御前正式提交",
                    Filing.ByLeave => "先取御前许可，再提改革",
                    _ => "以政府名义正式提交"
                }, "filed", () => Require(_bill.Submit(by, by == Filing.ByLeave)));
                if (by != Filing.Government)
                    Finish("bypass", "未请旨，径以政府名义提交", "签呈退还", () =>
                    {
                        Require(!_bill.Submit(Filing.Government));
                        return "办事机构查不到本案所需的御前手续。草案仍在，正式收件和拨款都没有发生。";
                    });
                break;
            case "filed":
                bool large = _bill.Kind == BillKind.DesignatedReform;
                Show("收件簿上的朱印", large
                    ? "重大改革需要五点，常会先排两件重审案后只余三点。试案允许另花四点政治点数开一次临时会。"
                    : "两件退回案先占两点。余下三点足够排本案。议会收件、表决、签署与施行各有时刻。");
                Offer("schedule", large ? "另开临时会审议" : "排入本月常会", "hearing", () => Require(_bill.Schedule(large)));
                break;
            case "hearing":
                void Poll(bool won) => Require(_bill.Hear(OfficeRoll.Winter(
                    _bill.Kind == BillKind.DesignatedReform ? HouseQuestion.Reform : HouseQuestion.Ordinary, House, won)));
                Show("四十六人到齐", "「你答应的是提请审议，还是叫它通过？」财政部来人低声问。议长伸出手，拿走最后一张票。这里比较两份到会记录，均为合法开议。");
                Offer("pass", "一名独立议员支持，二十四票", "passed", () => Poll(true));
                Offer("tie", "双方各得二十三票", "tie", () => Poll(false));
                break;
            case "tie":
                Show("法案打成平手", _bill.Roll!.Result + "双方都有票，皇帝可投决胜票。信任动议另有门槛。");
                Offer("yes", "奥斯温投赞成", "passed", () => Require(_bill.Roll!.DecideTie(true)));
                Finish("no", "奥斯温投反对", "议案未过", () =>
                {
                    Require(_bill.Roll!.DecideTie(false));
                    return "法案未获通过，没有新拨款。普通预算受挫不能自行触发倒阁。";
                });
                break;
            case "passed":
                Show("议长已落槌", _bill.Roll!.Result + (_bill.Roll.CastingVote == true ? "御前决胜票赞成。" : "") +
                    "法案通过。账上尚无新增授权。此案按默认手续签署，两日后施行。");
                Offer("seal", "履行法定签署", "signed", () => Require(_bill.Sign(true)));
                break;
            case "signed":
                long effective = _bill.EffectiveAt!.Value;
                Show("等到施行日", $"现为 {At(Office.Minute)}，{At(effective)} 才生效。不能据签名提前付款。");
                Finish("effect", "到生效日核款", "市库的第二张收条", () =>
                {
                    Office.AdvanceTo(effective);
                    if (_bill.Kind != BillKind.Treasury)
                        return "规则如期生效。它没有附带新的财政授权，市库不会凭公示条款或制度改革自动收到钱。";
                    Require(_bill.Transfer(1999));
                    return $"生效授权 {_bill.Authorized} 洛朗，今日国库只实转 {_bill.Transferred} 洛朗，欠一洛朗。实领另核。";
                });
                break;
            default: throw new InvalidOperationException(Page);
        }
    }
}
