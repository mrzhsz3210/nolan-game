using System.Globalization;
using Nolan.Core.Assembly;
using Nolan.Core.Chance;
using static Nolan.Core.Winter.Politics.WinterPoliticsData;
using static Nolan.Core.Winter.Politics.PolicyProgram;

namespace Nolan.Core.Winter.Politics;

/// <summary>切片外的对照演练。使用独立的合成历史，不读取也不改写进行中的篇章。</summary>
public static partial class WinterCabinet
{
    public static string[] Comparisons()
    {
        var authorized = new PolicyProgram(Rates).Start(Mandate).AdvanceTo(Mandate.WorkMinutes);
        var working = authorized.Start(Works).Start(Bank).AdvanceTo(17 * Day);
        var forced = new Focus("urgent", "紧急调度", 14 * Day, true);
        var insert = working.Insert(forced).AdvanceTo(31 * Day);
        var takeover = working.TakeOver(forced, Urgency.EssentialSupply).AdvanceTo(31 * Day);
        long totalA = (insert.AdvanceTo(60 * Day).Completed[PolicyIds.Bank] - Mandate.WorkMinutes) / Day;
        long totalB = (takeover.AdvanceTo(60 * Day).Completed[PolicyIds.Bank] - Mandate.WorkMinutes) / Day;

        var november = new DateOnly(1028, 11, 10);
        var input = new CabinetInput(november.DayNumber - Epoch.DayNumber, true, true, true, true, 25, "b",
            "budget", "open", false, "yes", "sign", false, false);
        var annual = Evaluate(input);
        var extra = Evaluate(input with { Agenda = "extra" });
        var later = Evaluate(input with { Day = input.Day + 30 });
        var missing = Evaluate(input with { Agenda = "extra", Deal = "none" });

        var sponsor = new Speaker(Reform);
        var pledged = Opening.Confirm(Relief, sponsor);
        var split = pledged.Split(Reform, "coalition-split", ["audit"]);
        var vote = split.Divide(Relief, "prior", AssemblyMatter.Ordinary, split.Deputies.Keys.Except(["member-01"]),
            BaseVotes.SetItem(new("coalition-split"), Ballot.No));
        var guaranteed = vote.Votes.Count(v => v.Confirmed);

        var old = Opening.Confirm(Relief, Swing);
        var district = Districts.Single(d => d.Id == "plain");
        var nominee = new Nominee("seat-22", new("new-22", Reform, "audit"));
        var firstPoll = new DateOnly(1031, 11, 1);
        var election = new GeneralElection(firstPoll, firstPoll, old, Districts, CityCouncils)
            .Propose(ProposedList(old, district, "joint", nominee));
        foreach (var city in district.Cities)
            election = election.Vote(city, "joint", [Reform]);
        var consent = election.Vote("魏登哈芬", "joint", [Reform, Rural]);
        var next = consent.Register("joint", firstPoll.AddDays(5));
        var votes = BaseVotes.SetItem(new(Labor), Ballot.Yes).SetItem(new(Rural), Ballot.No)
            .SetItem(new("member-30", true), Ballot.Abstain);
        var oldVote = consent.House.Divide(Relief, "review", AssemblyMatter.Ordinary, old.Deputies.Keys, votes);
        var newVote = next.House.Divide(Relief, "review", AssemblyMatter.Ordinary, next.House.Deputies.Keys, votes);

        var repeated = new Legislature(old, Epoch, 100m, ReturnPrices).File(Relief, "register", Motion.Supplement)
            .OpenRegular().Schedule(Relief);
        for (int i = 0; i < 5; i++)
        {
            if (i > 0)
                repeated = repeated.Advance(Epoch.AddMonths(i)).OpenRegular();
            repeated = repeated.Vote(Relief, old.Deputies.Keys, BaseVotes).BreakTie(Relief, true).Assent(Relief, true);
        }
        var history = repeated.Bills[Relief];

        // 两条对照共用这份设相修正案。每个成员城市以本市议席单独表决，白榆最后开会。
        var constitution = new Legislature(Opening, firstPoll, 100m, ReturnPrices, CityCouncils.Keys)
            .File("executive", "appointed-limited", Motion.Constitution, establishesExecutive: true)
            .OpenRegular().Schedule("executive").Vote("executive", Opening.Deputies.Keys, RoutineVotes);
        var towns = Districts.SelectMany(d => d.Cities).Where(city => city != "白榆").Append("白榆").ToArray();
        for (int i = 0; i < towns.Length - 1; i++)
        {
            string[] supporters = i < 13 ? [Reform, "local"] : [Rural];
            constitution = RecordTown(i, supporters);
        }
        var waiting = constitution.Bills["executive"];
        var enacted = RecordTown(towns.Length - 1, [Reform])
            .Assent("executive", effective: new DateOnly(firstPoll.Year + 1, 1, 1));
        var act = enacted.Bills["executive"];

        Legislature RecordTown(int index, string[] supporters) =>
            constitution.Advance(firstPoll.AddDays(index + 1)).ReceiveConsent("executive", towns[index],
                CityCouncils[towns[index]].Supporting(supporters) > 50m);

        var session = authorized.Start(new(PolicyIds.BanPowers, "整顿", Day)).AdvanceTo(8 * Day)
            .Start(Shipping).Start(Storage);
        var court = new RoyalPolitics(session, new Legislature(Opening, firstPoll, 100m, ReturnPrices),
            new ChanceSession(1).Capture(), CityCouncils);
        var party = court.Found(FoundingPlan.Public, RoutineVotes);
        var monopoly = party.DeclareSoleParty(false, true, true);
        var banned = court.Ban(Reform, true);
        var roster = banned.Parliament.House.Roster;
        var choice = banned.AdvanceTo(400 * Day);
        var exits = BanRoutes.Select(route => choice.ChooseDirection(route.Id, LeaderDisposition.Free)
            .AdvanceTo(400 * Day)).ToArray();

        var withdrawal = authorized.Start(Storage).Start(Shipping with { WorkMinutes = 40 * Day })
            .AdvanceTo(Mandate.WorkMinutes + 35 * Day).ChangeWorkByEvent(Shipping.Id, 5 * Day / 2)
            .ChangeMandate(false, true);
        var promotion = withdrawal.AdvanceTo(withdrawal.Minute + 35 * Day);
        var restored = withdrawal.AdvanceTo(withdrawal.Minute + 10 * Day).ChangeMandate(true, true);
        var rejected = new Legislature(Opening, november, 100m, ReturnPrices)
            .File(Budget, "annual", Motion.AnnualBudget).File(Relief, "register", Motion.Supplement)
            .OpenRegular().Schedule(Budget).Schedule(Relief)
            .Vote(Budget, Opening.Deputies.Keys, BaseVotes).Vote(Relief, Opening.Deputies.Keys, BaseVotes)
            .Advance(november.AddMonths(1)).OpenRegular();
        var resubmit = rejected.Bills[Relief].ResubmitFrom!.Value;

        return
        [
            $"同样停十四日，复工差几天？\n工务和银行同时开办。第十日插进紧急调度，银行仍可积累到 {insert.Secondary!.CompletedDays} 日进度，两项原国策共用 {totalA} 日。改为整树接管，银行停在 {takeover.Secondary!.CompletedDays} 日，两项共用 {totalB} 日。",

            $"多开一次会，能赶上十一月吗？\n邮运旧案和年度预算排定，常会只剩 {annual.AgendaLeft} 点。追加冬赈要 2 点，等下月常会可在{SignedOn(later, "十二月十日")}。另付 {annual.Points - extra.Points:0} 政治点召临时会议，同一份追加案可在{SignedOn(extra, "十一月十日")}。",

            $"第二十二席手里的一票\n不再交涉，追加案得 {missing.Yes} 票赞成、{missing.No} 票反对。若接受公开修正，承诺把名册交回复核，票数变成 {extra.Yes} 对 {extra.No}，皇帝才有决胜票。签署后的复核还得另办，拨款也要查实际到户。",

            $"四城为何只算两城同意？\n魏登哈芬恰有 {CityCouncils["魏登哈芬"].Supporting([Reform])}% 的地方议席赞成，平原名单只有 {election.ApprovedBy("joint")} 城通过。再有一派加入，支持升至 {CityCouncils["魏登哈芬"].Supporting([Reform, Rural])}%，得到第 {consent.ApprovedBy("joint")} 城同意。直到登记，第二十二席仍由原代表履职。",

            $"把重审移到登记以后\n同一份追加案，登记前 {oldVote.Yes} 票赞成、{oldVote.No} 票反对、{oldVote.Abstain} 票弃权。登记后原代表离任，个人承诺随之失效，新人跟随党团，变为 {newVote.Yes} 票赞成、{newVote.No} 票反对。旧表决簿仍认原来的票。",

            $"党团分了，约好的票还在吗？\n议政党 {pledged.CountParty(Reform)} 席分成 {split.CountParty(Reform)} 席和 {split.CountParty("coalition-split")} 席。联盟只剩 {split.CountAlliance("chamber")} 席，已答应支持冬赈的仍有 {split.ConfirmedSeats(Relief)} 席。这天新党一人缺席，真正兑现 {guaranteed} 票。新议案须另谈。",

            $"第五次还能退回吗？\n试从 100 威望起步。连续退回 {history.Returns.Length} 次还剩 {repeated.Prestige}，再退一次要 {repeated.NextReturnCost(Relief)}。法案重审满足签署条件，{(history.Signed.HasValue ? "皇帝必须签署" : "仍需办理")}。先前的惩罚就算到期，也不会把花掉的威望还回来。",

            $"十四城批准，今天便能用吗？\n冬赈追加无须逐城批准。设相修宪经中央通过后，{waiting.Cities.Count} 城表决，只有 {waiting.ApprovedCities} 城赞成。白榆成为第 {act.ApprovedCities} 城，皇帝才能签署用玺。此例另订 {act.Effective!.Value.Year} 年元旦施行。",

            $"建党以后还能继续开会吗？\n御前派原有 {court.Parliament.House.CountParty(Crown)} 人，本次 {party.Retained} 人留任，{(party.CanGovern ? "冬赈议事照常" : "议事中止")}。后续发生关键事件，皇帝另行选定唯一合法政党，才{(monopoly.Dissolved ? "解散议会" : "保留议会")}。这段经历在此结束，不能再追加拨款。",

            $"取缔以后，谁留在席上？\n议政党遭取缔，{banned.Parliament.House.Vacancies.Count} 席暂缺，一席注销。在任 {roster.IncumbentCount} 人，普通案需 {roster.RequiredAttendance(AssemblyMatter.Ordinary)} 人，重大改革需 {roster.RequiredAttendance(AssemblyMatter.MajorInstitutionalReform)} 人。另试 {exits.Count(e => e.ChapterClosed)} 条终局路线，各历 {(exits[0].Program.Minute - session.Minute) / Day} 日，都不再返回原国策树。",

            $"收回敕令后，冬运还能办完吗？\n仓储还需 35 日。次槽关闭，冬运保留 {promotion.Primary!.CompletedDays} 日进度，停办时不扣点。仓储办结，冬运自动升到首槽。从收权算共需 {FinishAfter(promotion)} 日。若第十日恢复授权，两项共需 {FinishAfter(restored)} 日。",

            $"同被否决，哪一案下月能再议？\n十一月同样的票数否决了两案。年度预算在十二月重新排入，常会还剩 {rejected.Session!.Left} 点。普通追加虽放得下，却要等到 {resubmit.Year} 年 {resubmit.Month} 月 {resubmit.Day} 日才能重提。",

            WorkshopVotes(),
            ReformAndSuccession(court, enacted),
            WhatWasPromised(november),
            MediationComparison(court)
        ];

        static string SignedOn(CabinetView view, string date) => view.Funded ? date + "签署" : date + "继续等候";
        string FinishAfter(PolicyProgram state)
        {
            var finish = state.AdvanceTo(withdrawal.Minute + 60 * Day).Completed[Shipping.Id];
            return ((finish - withdrawal.Minute) / (decimal)Day).ToString(CultureInfo.InvariantCulture);
        }
    }

    private static string MediationComparison(RoyalPolitics court)
    {
        var house = court.Parliament.House.Confirm(Relief, new(Reform));
        var budget = court.Program.Spend(court.Program.Points - AuditDispute.MediationPrice!.Value);
        var book = court.Parliament.WithChamber(house);
        var before = new RoyalPolitics(budget, book, court.Random, court.Towns);
        var shortfall = new RoyalPolitics(budget.Spend(1), book, court.Random, court.Towns);
        var offer = before.PreviewMediation(AuditDispute);
        var agreed = before.SettleDispute(AuditDispute, mediate: true);
        var divided = before.SettleDispute(AuditDispute, mediate: false);
        var kept = AuditVote(agreed);
        var split = AuditVote(divided);
        string blocked = shortfall.PreviewMediation(AuditDispute).Available ? "仍可调解" : "不能调解";
        int pledged = agreed.Parliament.House.ConfirmedSeats(Relief);
        int inherited = divided.Parliament.House.ConfirmedSeats(Relief);
        return $"请五位议员再坐一会儿\n议政党 {offer.Departing} 人要另立新党。试付 {before.Program.Points - agreed.Program.Points:0} 政治点调解，新核账案依盟约 {kept.Yes} 比 {kept.No}。任其分党则 {split.Yes} 比 {split.No}。冬赈原先已约 {pledged} 票，分党后仍有 {inherited} 票。只剩 {shortfall.Program.Points:0} 点时{blocked}。";

        static Division AuditVote(RoyalPolitics decision)
        {
            const string bill = "new-audit";
            var voters = decision.Parliament.House.ConfirmAlliance(bill, "chamber", ["audit"]);
            var opposition = voters.Deputies.Values.Select(member => member.Voice).Distinct()
                .ToDictionary(speaker => speaker, _ => Ballot.No);
            return voters.Divide(bill, "audit-only", AssemblyMatter.Ordinary, voters.Deputies.Keys, opposition);
        }
    }

    private static string WorkshopVotes()
    {
        var debated = WhiteElm.Observe(WorkshopLetter);
        var prior = new Council(new Dictionary<string, decimal> { [Reform] = 70m, [Labor] = 30m });
        decimal Poll(bool expanded) => MunicipalPoll.Count("assembly", debated, prior,
            [new(Reform, PublicCurrent.Parliament, 1), new(Labor, PublicCurrent.Reform, -1)],
            new(50, .02m, false, false, expanded, false), new ChanceSession(27).Capture()).Council.Shares[Labor];
        return string.Create(CultureInfo.InvariantCulture,
            $"来信能改变多少议席？\n作坊来信后，白榆支持社会改良的居民从 {WhiteElm.Shares[PublicCurrent.Reform]}% 增至 {debated.Shares[PublicCurrent.Reform]}%。以两派试选，官员互选时劳工派分得 {Poll(false):0.00}% 市议席。仅扩大选民范围，改得 {Poll(true):0.00}%。中央代表仍待推举。");
    }

    private static string ReformAndSuccession(RoyalPolitics court, Legislature enacted)
    {
        var law = enacted.Bills["executive"];
        var pending = new RoyalPolitics(court.Program, enacted, court.Random, court.Towns);
        long until = law.Effective!.Value.DayNumber - enacted.Today.DayNumber;
        var appointed = pending.AdvanceTo(court.Program.Minute + until * Day).AppointExecutive(law.Id);
        var inherited = appointed.Abdicate(true, true);
        string role = appointed.Princess == ExecutivePower.LegalHead ? "法定行政首脑" : "政务会议主持人";
        return $"主持政务就能继位吗？\n设相修宪获中央通过、{law.ApprovedCities} 城批准，皇帝签署用玺。次年生效后，伊蕾娜受任宰相，成为{role}，奥斯温仍{(appointed.CanGovern ? "在位" : "已退位")}。退位书另经亲署用玺、法院核验、议会登记，所载时刻也已到，奥斯温卸任，伊蕾娜同刻{(inherited.Princess == ExecutivePower.Sovereign ? "继承皇位" : "保留原职")}。";
    }

    private static string WhatWasPromised(DateOnly date)
    {
        var passed = new Legislature(Opening, date, 100, ReturnPrices).File(Relief, "review", Motion.Supplement)
            .OpenRegular().Schedule(Relief).Vote(Relief, Opening.Deputies.Keys, RoutineVotes).Assent(Relief);
        string Check(PromiseTerms terms)
        {
            var closed = new PoliticalPromises().Accept(terms, date.AddDays(-5)).Observe(passed.Bills[Relief])
                .RecordExecution(Relief, PromiseTarget.IssueReview, date).CloseDay(terms.Deadline);
            return closed.Items[terms.Id].Status == PromiseStatus.Kept ? "履约" : "失约";
        }
        var delivery = ReviewPromise with { Text = "把救济送到各户", Target = PromiseTarget.DeliverRelief };
        return $"提交复核令，算兑现了吗？\n十一月十日，追加案签署，当天另交复核令。次年一月末仍无到户记录。若答应的是「{ReviewPromise.Text}」，此时记为{Check(ReviewPromise)}。只改承诺为「{delivery.Text}」，便记为{Check(delivery)}。";
    }
}
