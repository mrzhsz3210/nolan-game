using Nolan.Core.Winter.Office;

internal static partial class Program
{
    private static void IntegrityOverTime()
    {
        var campaign = new IntegrityCampaign();
        var old = new IntegrityRecord("baiyu", 10, 85, new(2000, 0, 300));
        var reformed = new IntegrityRecord("finance", 10, 85, new(0, 0, 700));
        var clean = new IntegrityRecord("agriculture", 0, 5, new(0, 0, 0));
        var conditions = new WorkingConditions(Monopoly: true);
        for (int i = 1; i <= 12; i++)
        {
            Check(clean.MonthEnd(i, new(), campaign));
            Check(old.MonthEnd(i, conditions, campaign));
            Check(reformed.MonthEnd(i, conditions with { ProcurementReformed = true }, campaign));
            Check(!reformed.MonthEnd(i, conditions, campaign));
            reformed.Discover($"old-{i}");
        }
        Check(clean.Current == 0 && reformed.Current == 0 && old.Current > 10);
        Check(reformed.Practice < 85 && old.Practice > 85 && reformed.KnownCases == 12);
        Check(!reformed.Discover("old-1") && reformed.Current == 0);
        Check(IntegrityRecord.WeightedLevel([old, reformed], IntegrityWeight.People) == old.Current);
        Check(IntegrityRecord.WeightedLevel([old, reformed], IntegrityWeight.PublicFunds) == 0.3m * old.Current);
        Check(IntegrityRecord.WeightedLevel([old, reformed], IntegrityWeight.Production) == null);
        Check(old.Event("scandal", 100) && !old.Event("scandal", 100));
        Check(old.ServicePenalty == 20 && campaign.ServiceRate(170, old) == 150);
        Check(old.Event("restitution", -100) && old.Current == 0);
        Throws<ArgumentException>(() => IntegrityRecord.WeightedLevel([old, old], IntegrityWeight.PublicFunds));
    }

    private static void CampaignLimits()
    {
        var unit = new IntegrityRecord("baiyu", 0, 20, new(1000, 1, 10));
        var campaign = new IntegrityCampaign();
        Check(!campaign.Start(false, true, 60, out bool first) && !first);
        Check(!campaign.Start(true, false, 60, out _));
        Check(campaign.Start(true, true, 60, out first) && first);
        Check(!campaign.Start(true, true, 60, out _) && campaign.Count == 1);
        Check(campaign.ServiceRate(100, unit) == 90 && campaign.MonthlyAdjustment == -3);
        campaign.AdvanceTo(Days(60) - 1);
        Check(campaign.InForce);
        campaign.AdvanceTo(Days(60));
        Check(!campaign.InForce && campaign.MonthlyAdjustment == 0 && campaign.ServiceRate(100, unit) == 100);
        Check(campaign.Start(true, true, 60, out first) && !first);
        Check(campaign.ServiceRate(100, unit) == 85);
    }

    private static void PracticeAndExpiry()
    {
        var campaign = new IntegrityCampaign();
        var city = new IntegrityRecord("baiyu", 0, 85, new(2000, 0, 900));
        var ministry = new IntegrityRecord("finance", 0, 75, new(0, 0, 100));
        var clean = new IntegrityRecord("capital", 0, 10, new(0, 0, 1000));
        for (int m = 0; m < 5; m++) campaign.ObserveMonth(m, [city]);
        Check(campaign.Active.IsEmpty);
        for (int m = 5; m < 8; m++) campaign.ObserveMonth(m, [city, ministry]);
        Check(campaign.ServiceRate(100, city) == 95);
        campaign.Start(true, true, 30, out _);
        Check(campaign.ServiceRate(100, city) == 90 && campaign.Active.Length == 1);
        campaign.AdvanceTo(Days(30));
        Check(campaign.ServiceRate(100, city) == 95);
        campaign.Start(true, true, 90, out _);
        for (int m = 8; m < 11; m++) campaign.ObserveMonth(m, [clean]);
        campaign.AdvanceTo(Days(120));
        Check(campaign.Active.IsEmpty && campaign.ServiceRate(100, city) == 100);
    }

    private static void RouteMatrix()
    {
        // 资金、实物、处置和证据独立变化。预期不共享实现中的分发速度和办案耗时。
        int paths = 0;
        foreach (var cause in new[] { "address", "neglect", "erase" })
        foreach (var plan in new[] { "aid", "ledger" })
        foreach (var probe in new[] { "field", "books" })
        foreach (var response in new[] { "restore", "refer", "hold" })
        foreach (int fund in new[] { -1, Day(11, 10), Day(12, 5), Day(12, 10) })
        foreach (int arrival in new[] { -1, Day(12, 22) })
        for (int flags = 0; flags < 32; flags++)
        {
            var input = Normal with
            {
                Cause = cause, Plan = plan, Probe = probe, Response = response,
                FundDay = fund, ArrivalDay = arrival, Workers = (flags & 1) != 0, Petition = (flags & 2) != 0,
                Inspector = (flags & 4) != 0, AuditBoost = (flags & 8) != 0, Expedite = (flags & 16) != 0
            };
            var result = WinterOffice.Evaluate(input);
            Check(result.Verified && result.Eligible == 1000);
            Check(result.Delivered is >= 800 and <= 1000 && result.Delivered + result.Missing == 1000);
            Check(result.Transfer == (fund < 0 ? 0 : 2000));
            Check(result.Reissued == (result.Delivered - 800) * 10m && result.Reissued <= result.Transfer);
            Check(result.Recovered == 0 && result.Delivered <= result.Listed);
            Check((result.Delivered > 800) == (fund >= 0 && arrival >= 0 && response != "hold"));
            Check(result.EmergencyHomes == (plan == "aid" ? 60 : 20));
            var closed = WinterOffice.Evaluate(input with { Day = Day(12, 31) + 1 });
            Check(closed.Delivered >= result.Delivered && closed.Delivered + closed.Missing == 1000);
            Check(closed.Reissued == (closed.Delivered - 800) * 10m && closed.Reissued <= closed.Transfer);
            Check((closed.Delivered > 800) == (fund >= 0 && arrival >= 0 && response != "hold"));
            paths++;
        }
        Check(paths == 9216);
    }
}
