using static Nolan.Core.Winter.Office.AdministrativeDesk;

namespace Nolan.Core.Winter.Office;

/// <summary>
/// 白榆冬赈的试演数据和事件表。只从输入重建一条确定的行政记录，不读机器时间，不另向全国总账扣费。
/// 事件发生日的起点处理指令，发放量按随后实际经过的整日计。这里没有任何针对皇帝的调查入口。
/// </summary>
public static partial class WinterOffice
{
    private static readonly int Edict = Date(1, 8), Delegate = Date(9, 1), Return = Date(11, 1),
        Council = Date(12, 1), Urge = Date(12, 3), Choose = Date(12, 4),
        Testimony = Date(12, 12), Petition = Date(12, 17), Remedy = Date(12, 25);

    private const int ListedAtStart = 800, Entitled = 1000;
    private const int Evening = 18 * 60;
    private const decimal PerHouse = 10m;
    private static int Date(int month, int day) => new DateOnly(1028, month, day).DayOfYear - 1;
    private static long At(long day) => day * Day;

    private static readonly OfficeNode[] Nodes =
    [
        new("meeting", Day, [], []),
        new("field", 14 * Day, [Ministry.Interior], ["meeting"], Local: true, Review: true),
        new("books", 19 * Day, [Ministry.Finance], ["meeting"], Local: true, Review: true)
    ];

    private static readonly CabinetMotion[] Motions =
    [
        new(Agenda.Routine, Proposal.CollectReports, Ministry.Interior, Day),
        new(Agenda.Relief, Proposal.AidFirst, Ministry.Relief, 10 * Day, Confirm: true),
        new(Agenda.Relief, Proposal.LedgerFirst, Ministry.Finance, 10 * Day, Confirm: true)
    ];

    public static OfficeView Evaluate(OfficeInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentOutOfRangeException.ThrowIfNegative(input.Day);
        ArgumentOutOfRangeException.ThrowIfNegative(input.TransferLimit);
        if(input.ExtraStation is <0 or >1)throw new ArgumentOutOfRangeException(nameof(input.ExtraStation));
        if (input.DayMinute is < 0 or >= Day) throw new ArgumentOutOfRangeException(nameof(input.DayMinute));
        int now = input.Day;
        long current = At(now) + input.DayMinute;
        bool chair = now >= Edict && input.Authorized;
        bool delegated = chair && now >= Delegate && input.Delegated;
        bool reported = chair && now >= Return;
        bool complaint = reported && now >= Council;
        bool signed = complaint && input.Plan is "aid" or "ledger";
        bool aid = signed && input.Plan == "aid";
        bool workers = complaint && current >= At(Testimony) + Evening && input.Workers;
        bool petition = complaint && current >= At(Petition) + Evening && input.Petition;
        bool field = signed && now >= Choose && input.Probe == "field";
        bool books = signed && now >= Choose && input.Probe == "books";
        bool answer = signed && now >= Remedy;
        bool refer = answer && input.Response == "refer";
        bool amend = refer || answer && input.Response == "restore";
        bool held = answer && input.Response == "hold";
        bool fund = chair && input.FundDay >= 0 && input.FundDay <= now;
        bool cargo = chair && input.ArrivalDay >= 0 && input.ArrivalDay <= now;

        var desk = new AdministrativeDesk(Nodes, 25);
        desk.SetAuthority(chair);
        desk.SetEfficiency(Ministry.Interior, 120);
        desk.SetEfficiency(Ministry.Finance, 120);
        desk.SetCityEfficiency(80);
        var cabinet = new Cabinet(Motions, []);
        if (reported)
        {
            cabinet.AdvanceTo(At(Return));
            cabinet.Convene(Sitting.Standing, chair);
            cabinet.Adopt(Proposal.CollectReports, chair, approvedScope: true, budgetAvailable: true);
        }
        if (signed)
        {
            desk.AdvanceTo(At(Council));
            cabinet.AdvanceTo(At(Council));
            // 依据是市府已批准的临时安置和中央的核查权限。追加款必须等另一份签批。
            if (desk.Start("meeting") != OfficeBlock.None || !cabinet.Convene(Sitting.Council, chair) ||
                !cabinet.Adopt(aid ? Proposal.AidFirst : Proposal.LedgerFirst, chair, true, true) ||
                !cabinet.Confirm(Agenda.Relief, chair))
                throw new InvalidOperationException("Invalid winter motion.");
        }

        bool expedited = false;
        int cityRate = signed && !aid ? 100 : 80;
        if (signed && now >= Urge && input.Expedite)
        {
            desk.AdvanceTo(At(Urge));
            expedited = desk.Request(OfficeAction.Expedite, "baiyu") == OfficeBlock.None;
            if (expedited) cityRate += 20;
        }
        desk.SetCityEfficiency(cityRate);
        if (input.AuditBoost) desk.ApplyAuditResearch(20);
        if (field || books)
        {
            desk.AdvanceTo(At(Choose));
            if (desk.Start(input.Probe) != OfficeBlock.None)
                throw new InvalidOperationException("Winter review unavailable.");
        }

        // 只改变后段速度，不可因跨篇证词回填此前的工日。
        if (workers)
        {
            desk.AdvanceTo(At(Testimony) + Evening);
            desk.SetCityEfficiency(cityRate += 10);
        }
        if (petition)
        {
            desk.AdvanceTo(At(Petition) + Evening);
            desk.SetCityEfficiency(cityRate + 10);
        }
        desk.AdvanceTo(current);
        cabinet.AdvanceTo(current);
        var instruction = cabinet.Item(Agenda.Relief);
        int remaining = instruction?.DueAt is long due ? (int)(Math.Max(0, due - current + Day - 1) / Day) : -1;
        bool cleared = cabinet.State(Agenda.Relief) == OrderState.Completed;
        int interim = !cleared ? 0 : aid ? 60 : 20;

        long? finished = field || books ? desk.CompletedAt(input.Probe) : null;
        bool verified = finished.HasValue;
        int listed = !reported ? 0 : verified && amend ? Entitled : ListedAtStart;
        int delivered = reported ? ListedAtStart : 0;
        // 清册与预算并不生成物资。转入市库后也必须核对名单、到货和补正决定。
        var funds = new ReliefAccount();
        long transferOn = Math.Max(Council + 10L, input.FundDay + 2L);
        if (fund && cleared && now >= transferOn && input.TransferLimit>0)
            funds = funds.Transfer(Math.Min(input.TransferLimit,(Entitled - ListedAtStart) * PerHouse)).Distribute(0, 0);
        long? fullyReceivedAt = null;
        if (finished is long verifiedAt && amend && cargo && funds.AtCity > 0)
        {
            long start = Math.Max(Math.Max(At(Remedy), verifiedAt), At(Math.Max(input.ArrivalDay, transferOn)));
            // 查款时留四名发放员逐笔对单。到次年元旦零时才包含十二月三十一日整日的发放。
            int capacity = 22 + (field ? 6 : 0) - (books ? 4 : 0) + (expedited ? 5 : 0) + (input.AuditBoost ? 3 : 0)
                + (workers ? 5 : 0) + (petition ? 5 : 0) + (aid ? 0 : 3) + 3*input.ExtraStation;
            long elapsedDays = Math.Max(0, current - start) / Day;
            int funded = (int)decimal.Floor(funds.AtCity/PerHouse);
            int households = (int)Math.Min(Math.Min(listed - delivered,funded), elapsedDays * capacity);
            if (households == listed - delivered)
                fullyReceivedAt = start + At((households + capacity - 1) / capacity);
            funds = funds.ReissueTo(households * PerHouse);
            delivered += households;
        }

        var dossier = CollectDocuments(input, desk.Mandate, reported, signed, aid, expedited, workers,
            petition, fund, cargo, transferOn, funds.Transferred, finished, books);
        var source = dossier.Evidence;
        RegisterCause cause = input.Cause switch
        {
            "address" => RegisterCause.Address, "neglect" => RegisterCause.Neglect, "erase" => RegisterCause.Erasure,
            _ => RegisterCause.Unresolved
        };
        var audit = RegisterReview.Check(Entitled, delivered, cause, funds.Diverted, source);
        // 补发完成不抹去原先的漏列。问责依据是原名单及当时的证据。
        var responsibility = RegisterReview.Check(Entitled, ListedAtStart, cause, funds.Diverted, source).Cause;
        long referredAt = Math.Max(At(Remedy), finished ?? 0);
        long conclusionAt = referredAt + At(input.Inspector ? 2 : 4);
        var verdict = refer && verified
            ? Refer(responsibility, source, input.Inspector, current >= conclusionAt)
            : Finding.Open;
        bool concluded = verdict != Finding.Open;
        // 九月实际交办内务，十二月另核救济专项。各部照章执行补正只计实际分工一次。
        if (delegated)
            desk.Dependence.Record("commission", 9, Ministry.Interior, personal: true, immediate: true);
        if (cleared)
        {
            desk.Dependence.Open("grant", Ministry.Relief);
            desk.Dependence.Record("order", 12, Ministry.Relief, aid, immediate: true, project: "grant");
        }
        if (verified && amend)
            desk.Dependence.Record("transfer-to-city", 12, Ministry.Relief, false, true, "grant");
        if (delivered == Entitled) desk.Dependence.Finish("grant");
        bool recognition=delegated && input.YardAccepted && current>=At(Return);
        var trust = EvaluateTrust(recognition,delegated, cleared, aid, expedited, verified, amend, held, refer,
            responsibility, concluded, referredAt, conclusionAt, fullyReceivedAt, current);

        var nodes = new List<string>();
        if (!chair)
            nodes.Add("待办 · 等待主持敕令");
        else
        {
            nodes.Add("已办 · 受命主持政务");
            if (signed)
                nodes.Add(cleared ? "已办 · 政务指令" : $"在办 · 指令尚余 {remaining} 日");
            else if (complaint) nodes.Add("待办 · 政务会议");
            if (field || books) nodes.Add((verified ? "已办 · " : "在办 · ") + (field ? "入户复核" : "清查款册"));
            else if (signed) nodes.Add("待办 · 选择核查办法");
            if (amend && verified)
                nodes.Add(delivered == Entitled ? "已办 · 补发结清" :
                    !fund ? "待办 · 追加未签准" :
                    funds.Transferred == 0 ? "待办 · 候款入库" : !cargo ? "待办 · 候实物到城" :
                    funds.AtCity < PerHouse ? "待办 · 候补尾款" : "在办 · 逐户补发");
            else if (verified || answer)
                nodes.Add(held ? "待办 · 暂缓补正" : !verified ? "待办 · 候复核" : "待办 · 补正名册");
            if (refer) nodes.Add((concluded ? "已办 · " : "在办 · ") + (input.Inspector ? "监察移送" : "部门复查"));
        }
        string evidence = !reported ? "尚无本期来报" : !complaint ? "只有市府清册，未核应领范围" :
            !verified ? "来信提示漏户，尚待交叉核对" :
            books ? "旧册、收讫簿与底稿已对读，未见公款转走的凭据" :
            workers && expedited && input.WitnessedDeletion && input.Cause=="erase" ? "入户记录、两版底册与改册目击证词相互印证" :
            workers && expedited ? "工日记录能协助入户复核，尚缺改册经过的直接证据" :
            "已核住户和签收，尚未查清资金去向";
        string finding = !reported ? "待市府报送" : !complaint ? "册内均已发放，覆盖范围待核" :
            !verified ? "漏登待核，不能据来信认定失职" : responsibility switch
            {
                RegisterCause.Address => "厂舍住址未更新",
                RegisterCause.Neglect => "补件已签收，长期搁置",
                RegisterCause.Erasure => "办结前曾故意删户",
                _ => "漏列属实，责任证据不足"
            };
        if (refer && verified)
        {
            string authority = input.Inspector ? "监察机关" : "主管部门";
            finding += verdict switch
            {
                Finding.Open => $"，{authority}在查",
                Finding.Inconclusive => $"，{authority}待补证",
                Finding.Unfounded => $"，{authority}核销不实指控",
                _ => $"，{authority}已查实，待处分"
            };
        }
        return new(chair, chair ? desk.DepartmentStatus(Ministry.Interior) : "待授权",
            chair ? desk.CityStatus : "待授权", nodes.ToArray(), remaining, cleared, verified,
            listed, audit.Eligible ?? -1, delivered, interim, audit.Missing ?? -1, funds.Transferred,
            funds.Recovered, funds.Reissued, finding, evidence, trust[Observer.Crown], trust[Observer.House],
            trust[Observer.Ministries], desk.Dependence.Overall, dossier.Titles.ToArray())
        {
            ResponsibilityReviewed=concluded, MonthlyRecognition=recognition,
            TransferDay=funds.Transferred>0?checked((int)transferOn):null
        };
    }

    private static OfficeDossier CollectDocuments(OfficeInput input, IrenaMandate mandate, bool reported,
        bool signed, bool aid, bool expedited, bool workers, bool petition, bool fund, bool cargo,
        long transferOn, decimal transferred, long? verifiedAt, bool books)
    {
        var papers = new List<OfficePaper>();
        void Add(string id, string title, int day, RecordSource proof = RecordSource.None,
            PaperRoute route = PaperRoute.Official, int minute = 0) =>
            papers.Add(new OfficePaper(id, title, "irena", At(day) + minute, At(day) + minute, proof, route));

        if (mandate.Holds(Power.Peruse))
        {
            Add("decree", "主持敕令", Edict);
            if (input.Delegated && input.Day >= Delegate) Add("commission", "御前交办笺", Delegate);
            if (reported)
            {
                Add("old", "上年清册 · 950 户列册，900 户签收", Return);
                Add("roll", "白榆清册 · 800 户列册，800 户签收", Return, RecordSource.CityList);
            }
            if (input.Day >= Council) Add("letter", "厂舍来信 · 有人未能登记", Council);
        }
        if (fund) Add("grant", "追加款签批 · 2,000 洛朗", input.FundDay);
        if (signed)
        {
            Add("plan", aid ? "社会事务部方案 · 临时食宿优先" : "财政部方案 · 核对旧册优先", Council);
            Add("protest", aid ? "随呈异议 · 财政部要求保留旧册" : "随呈异议 · 社会事务部请先救急", Council);
        }
        if (expedited) Add("draft", "催办回单 · 调取初稿与往次收件簿", Urge,
            RecordSource.OldRegister | RecordSource.PriorReceipt);
        if (workers) Add("workers", input.WitnessedDeletion && input.Cause=="erase" ? "工人证词 · 本人目击改册，经同意提交" :
            "工人证词 · 仅供核对工日与住户", Testimony,
            RecordSource.Visit | (input.WitnessedDeletion && input.Cause=="erase" ? RecordSource.Witness : RecordSource.None),
            PaperRoute.NamedWitness, Evening);
        if (petition) Add("petition", "具名委托 · 收件凭据仅供住址补登", Petition,
            RecordSource.None, PaperRoute.RegistrationOnly, Evening);
        if (cargo) Add("cargo", "实物入城回单", input.ArrivalDay);
        if (transferred > 0) Add("paid", $"市库收讫 · {transferred:#,##0.##} 洛朗", (int)transferOn);
        if (verifiedAt is long finished)
        {
            void File(string id, string title, RecordSource proof) =>
                papers.Add(new OfficePaper(id, title, "irena", finished, finished, proof));
            File("verified", "复核表 · 1,000 户应领，原册漏列 200 户", RecordSource.Census);
            if (books)
                File("books", "拨付、往次收件与改册记录",
                    RecordSource.OldRegister | RecordSource.Treasury | RecordSource.PriorReceipt |
                    RecordSource.WrittenRequest | (input.Cause == "erase" ? RecordSource.DeletionInstruction : 0));
            else
                File("visits", "厂舍访查和往次补件存根", RecordSource.Visit | RecordSource.WrittenRequest);
            if (input.Cause == "neglect" && (books || expedited))
                File("deadline", "旧案限期簿 · 往次申请逾期未办", RecordSource.OverdueRecord);
            if (input.Cause == "address")
                File("address", "住址异动底册 · 迁入厂舍后未更新", RecordSource.AddressHistory);
        }
        var dossier = new OfficeDossier("irena", papers);
        foreach (var paper in papers.Where(paper => paper.DeliveredAt <= At(input.Day) + input.DayMinute))
            dossier.Receive(paper.Id, paper.DeliveredAt, mandate,
                authorizedPurpose: paper.Id == "workers" && workers || paper.Id == "petition" && petition);
        return dossier;
    }

    private static Finding Refer(RegisterCause established, RecordSource source, bool built, bool due)
    {
        // 转交的是中央冬赈专项的使用情况。没有一般地方调查权，也不能自动移交皇室或私人经营资料。
        var (charge, materials) = RegisterReview.Referral(established, source);
        if (!built)
            return due ? new Allegation().Assess(charge, materials).Verdict : Finding.Open;
        var office = new Inspectorate();
        office.Establish(goldenAge: true, foundingFocus: true);
        const string id = "baiyu-grant";
        office.Open(new CaseRequest(id, Subject.CentralGrant, "baiyu", [charge]), 12, CaseOrigin.SpecialEvent);
        if (due) office.Assess(id, charge, materials);
        return office.File(id)!.Status;
    }

    private static OfficeTrust EvaluateTrust(bool recognition, bool delegated, bool cleared, bool aid, bool expedited,
        bool verified, bool amend, bool held, bool refer, RegisterCause cause, bool concluded,
        long referredAt, long conclusionAt, long? fullyReceivedAt, long current)
    {
        var trust = new OfficeTrust();
        if (delegated)
        {
            trust.Learn(Observer.Crown, "commission", At(Delegate), 2);
        }
        // 九月正式交办、十月验收后持续维持通行的月度评价是两件事。日后调卷和重读不再加分。
        if(recognition)trust.MonthEnd(10,1,0,0);
        if (expedited) trust.Learn(Observer.Ministries, "expedite", At(Urge), -1);
        if (cleared)
        {
            trust.Learn(Observer.Ministries, "order", At(Council + 10), aid ? 1 : 2);
            trust.Learn(Observer.Crown, "order", At(Council + 10), aid ? 2 : 1);
        }
        if (verified && (held || amend))
        {
            trust.Learn(Observer.Crown, "amendment", referredAt, amend ? 2 : -1);
            trust.Learn(Observer.Ministries, "amendment", referredAt,
                held ? -2 : refer && cause == RegisterCause.Unresolved ? -1 : 2);
            if (current >= referredAt + Day)
                trust.Learn(Observer.House, "hearing", referredAt + Day, held ? -3 : refer ? 3 : 1);
        }
        if (concluded)
            trust.Learn(Observer.Ministries, "conclusion", conclusionAt, cause == RegisterCause.Address ? 2 : 1);
        if (fullyReceivedAt is long completed)
            trust.Learn(Observer.House, "fully-received", completed, 2);
        return trust;
    }
}
