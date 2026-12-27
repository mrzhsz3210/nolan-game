namespace Nolan.Core.Winter.Office;

public static partial class WinterOffice
{
    /// <summary>独立的合成演练。这里包含开发对照资料，不能加入任何角色的来报或档案。</summary>
    public static string[] Comparisons()
    {
        var office = ExampleBatch(2);
        var ordinary = ExampleBatch(0);
        var register = new OfficeInput(Date(12, 31) + 1, true, true, true, true, Date(11, 10), Date(12, 20),
            "erase", "aid", true, "field", "refer", false, false, false);
        var visits = Evaluate(register);
        var books = Evaluate(register with { Probe = "books" });
        var control = new LocalAdministration("baiyu", 20);
        control.SetRights(new(LocalDomain.Works, LocalDomain.Works));
        string Start(Executive actor) => control.Begin(actor, TakeoverKind.Limited, LocalDomain.Works,
            60 * AdministrativeDesk.Day) ? "获准" : "未获准";
        string chaired = Start(Executive.Princess);
        string imperial = Start(Executive.Emperor);
        bool localBudget = !control.CanAdminister(Executive.Princess, LocalDomain.Finance, true);
        control.AdvanceTo(60 * AdministrativeDesk.Day);
        bool returned = control.Tenure == null;

        var account = new ReliefAccount().Transfer(100).Distribute(80, 20).RecoverTo(12);
        var after = account.ReissueTo(12);
        var high = new OfficeTrust(ministries: 70);
        var low = new OfficeTrust(ministries: 30);
        static string Staff(OfficeTrust record) =>
            record.ExtraStaff(Observer.Ministries, available: true) ? "愿意增派人手" : "只办本职工作";
        var letter = RegisterReview.Check(1000, 800, RegisterCause.Neglect, 0,
            RecordSource.CityList | RecordSource.Receipt | RecordSource.WrittenRequest | RecordSource.Census);

        var inquiry = new AdministrativeDesk([new OfficeNode("private", AdministrativeDesk.Day, [], [],
            CrownInquiry: true)], 25);
        inquiry.SetAuthority(true, formalBreak: false, inquiryMandate: true);
        bool initiallyClosed = inquiry.Inspect("private") == OfficeBlock.Authority;
        inquiry.SetAuthority(true, formalBreak: true, inquiryMandate: true);
        inquiry.Start("private");
        inquiry.AdvanceTo(AdministrativeDesk.Day);
        var receipt = new ProcurementRecord(true, true, 5, 4, null);
        var correspondence = receipt with { AgreementSeen = 10 };
        string Decision(ProcurementRecord record) => record.ExchangeProven(inquiry, "private") ? "能" : "不能";

        return
        [
            $"先查哪一本账？\n到次年元旦零时，入户复核已有 {visits.Delivered} 户领到冬赈，{visits.Finding}。改查款册，留四名发放员逐笔核对，有 {books.Delivered} 户领到，{books.Finding}。两边都没有证据证明有人侵吞公款。",
            $"主持敕令的边界\n白榆对中央的态度不变，工务接管的法律与国策已齐备。伊蕾娜以主持人身份下令{chaired}，换奥斯温下令则{imperial}。{(localBudget ? "市议会仍管本城预算" : "预算改由中央办理")}，六十日届满{(returned ? "交还工务" : "仍未交还")}。",
            $"追回以后，钱在哪里？\n中央拨付 {account.Transferred} 洛朗，经手人转走 {account.Diverted}。追回 {account.Recovered} 后，市库有 {account.AtCity}，居民实领仍是 {account.Delivered}。只增加补发这一步，实领升至 {after.Delivered}，还短 {after.HouseholdGap}，恰与未追回的款额相同。",
            $"三十七宗案件，几宗等处分？\n受理 {office.Received} 宗，查实 {office.Established}，证据不足 {office.Inconclusive}，举报不实 {office.Unfounded}，在查 {office.Open}。查实案件全按普通案时可批办 {ordinary.Batch.Length} 宗。改成其中 {office.MajorEstablished} 宗大案单独呈报，普通批次便只剩 {office.Batch.Length} 宗。",
            $"同一封信，两种答复\n同一批材料显示有 {letter.Missing} 户漏领。只改变各部对伊蕾娜的信任，信任较高时{Staff(high)}，较低时{Staff(low)}。具名补件、到信时点和收件凭据始终不变。",
            $"那一票怎样谈成？\n正式决裂前，专查奥斯温的行政策{(initiallyClosed ? "未开放" : "已开放")}。决裂后依法办完专项，单凭付款回单{Decision(receipt)}证明交换。再取得约定原件，{Decision(correspondence)}核实私下承诺。旧表决和旧付款都不重做。",
            .. ReformComparisons(),
            .. ChancellorComparisons()
        ];
    }

    internal static MonthlyCases ExampleBatch(int majorCount)
    {
        var office = new Inspectorate();
        office.Establish(true, true);
        for (int i = 0; i < 37; i++)
        {
            string id = FormattableString.Invariant($"winter-{i:00}");
            office.Open(new(id, Subject.CentralGrant, "baiyu", [Charge.Neglect], i < majorCount),
                12, CaseOrigin.SpecialEvent);
            if (i >= 31) continue;
            office.Assess(id, Charge.Neglect, i switch
            {
                < 19 => Proof.Receipt | Proof.DeadlineMissed,
                < 26 => Proof.Receipt,
                _ => Proof.Alibi
            });
        }
        return office.Summary(12);
    }
}
