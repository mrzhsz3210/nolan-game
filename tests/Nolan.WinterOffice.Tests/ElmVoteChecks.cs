using Nolan.Core.Winter.Office;

internal static partial class Program
{
    private static ElmVoteInput PrivateDeal => new("favor", true, true, true);
    private static ElmVoteView LastTicket(ElmVoteInput input, string path = "") =>
        WinterOffice.LastVote(input, path.Split(' ', StringSplitOptions.RemoveEmptyEntries));

    private static void LastTicketPrivacy()
    {
        // 玩家可见字段含按钮与证据标题，不能靠标题、费用或所需步骤提前区分两份不同的旧卷。
        static string Visible(ElmVoteInput input, string path) =>
            System.Text.Json.JsonSerializer.Serialize(LastTicket(input, path));
        var lawful = PrivateDeal with { Deal = "open" };
        foreach (string path in new[] { "", "start", "start finish", "receipt", "receipt start",
            "receipt start finish", "start finish receipt", "start finish receipt close" })
        {
            Check(Visible(PrivateDeal, path) == Visible(lawful, path));
            Check(Visible(PrivateDeal, path) == Visible(PrivateDeal with { AgreementKept = false }, path));
        }
        var early = PrivateDeal with { Broken = false };
        Check(LastTicket(early).Choices.Select(x => x.Id).SequenceEqual(["receipt", "close"]));
        Throws<ArgumentException>(() => LastTicket(early with { AllowWithdrawal = true }, "withdraw"));
        var account = LastTicket(early, "receipt");
        Check(account is { PayeeKnown: true, Investigated: false, AgreementKnown: false, Proven: false });
        Check(account.Papers.Length == 1 && !account.Papers[0].Contains("约定"));
        Check(Visible(early, "receipt") == Visible(lawful with { Broken = false }, "receipt"));
        var noWarrant = PrivateDeal with { Mandate = false };
        foreach (var no in new[] { early, noWarrant })
        {
            Throws<ArgumentException>(() => LastTicket(no, "start"));
            Throws<ArgumentException>(() => LastTicket(no, "receipt trace"));
            Throws<ArgumentException>(() => LastTicket(no, "receipt refer"));
        }
        var retired = PrivateDeal with { Chair = false };
        Check(LastTicket(retired).Choices.Single().Id == "close");
        Throws<ArgumentException>(() => LastTicket(retired, "receipt"));
        Throws<ArgumentException>(() => LastTicket(retired, "start"));
    }

    private static void LastTicketEvidence()
    {
        foreach (string deal in new[] { "", "none", "talk", "open", "favor" })
        for (int mask = 0; mask < 8; mask++)
        {
            bool ordered = (mask & 1) != 0, receipt = (mask & 2) != 0, kept = (mask & 4) != 0;
            var input = new ElmVoteInput(deal, ordered, receipt, kept);
            bool payee = ordered && receipt, promise = deal == "favor" && kept;
            var initial = LastTicket(input);
            Check(!initial.PayeeKnown && !initial.Proven && !initial.Investigated && initial.Papers.Length == 0);
            var payment = LastTicket(input, "receipt");
            Check(payment.PayeeKnown == payee && !payment.Proven && !payment.AgreementKnown);
            var memo = LastTicket(input, "start finish trace");
            Check(memo.AgreementKnown == promise && !memo.Proven && !memo.PayeeKnown);
            foreach (string path in new[] { "receipt start finish trace", "start finish trace receipt", "start finish receipt trace" })
            {
                var read = LastTicket(input, path);
                Check(read is { Investigated: true, Points: 0, Minutes: 1560, Working: false });
                Check(read.PayeeKnown == payee && read.AgreementKnown == promise);
                Check(read.Papers.Length == (payee ? 1 : 0) + (promise ? 1 : 0));
                Check(read.Proven == (promise && payee) && read.MayRefer == read.Proven);
                Check(read.Choices.Any(x => x.Id == "refer") == read.MayRefer);
                if (!read.Proven) Throws<ArgumentException>(() => LastTicket(input, path + " refer"));
                var archived = LastTicket(input, path + " close");
                Check(archived.Closed && !archived.MayRefer && !archived.Referred && archived.Proven == read.Proven);
            }
        }
    }

    private static void LastTicketReplay()
    {
        var regular = PrivateDeal;
        var working = LastTicket(regular, "start");
        Check(working is { Investigated: false, Working: true, Minutes: 0, Points: 4 });
        Check(working.Choices.Single().Id == "finish");
        Check(LastTicket(regular, "start finish") is { Investigated: true, Working: false, Minutes: 1440, Points: 4 });
        const string proven = "receipt start finish trace";
        var started = LastTicket(regular, proven);
        Check(started.MayRefer && started.OriginalsHeld && !started.Referred);
        var sent = LastTicket(regular, proven + " refer");
        Check(sent is { Closed: true, Proven: true, Referred: true, MayRefer: false, OriginalsHeld: false });
        Check(sent.Choices.Length == 0 && sent.Papers.Length == 2 && sent.History.Length == 5);
        sent.History[0] = "改写";
        sent.Papers[0] = "外来材料";
        var copy = LastTicket(regular, proven + " refer");
        Check(copy.History[0] != sent.History[0] && copy.Papers[0] != sent.Papers[0] && copy.Points == 0);
        foreach (string invalid in new[] { "trace", "refer", "start trace", "start receipt", "start close",
            "start finish start", "start finish trace trace", "receipt receipt", "withdraw", "close receipt",
            proven + " refer refer", proven + " refer close", proven + " withdraw" })
            Throws<ArgumentException>(() => LastTicket(regular, invalid));
        Throws<ArgumentException>(() => LastTicket(regular with { Deal = "other" }));
    }

    private static void LastTicketWithdrawal()
    {
        var input = PrivateDeal with { AllowWithdrawal = true };
        var stopped = LastTicket(input, "receipt start withdraw");
        Check(stopped is { Working: false, PayeeKnown: true, OriginalsHeld: false, Investigated: false,
            Proven: false, Minutes: 60, Points: 0 });
        Check(stopped.Choices.Single().Id == "close" && stopped.Papers.Length == 1);
        Throws<ArgumentException>(() => LastTicket(input, "receipt start withdraw finish"));
        Throws<ArgumentException>(() => LastTicket(input, "receipt start finish withdraw trace"));
        var known = LastTicket(input, "receipt start finish trace withdraw");
        Check(known is { Proven: true, MayRefer: false, Referred: false, OriginalsHeld: false });
        Check(known.Papers.Length == 2 && known.Choices.Single().Id == "close");
        Throws<ArgumentException>(() => LastTicket(input, "receipt start finish trace withdraw refer"));
    }
}
