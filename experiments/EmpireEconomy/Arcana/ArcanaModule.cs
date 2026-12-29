using static System.Math;

namespace Nolan.EmpireEconomy;

/// <summary>同一工场的当月观察。余力是随班持证者的一份相对样本，不能反推某个具名人物。</summary>
public readonly record struct ArcanaReading(
    string Use, string Element, int Eligible, int Operators, int Fitters, int Mentors, int PendingRecognition,
    int Qualified, decimal Practice, decimal Load, decimal Calibration, decimal DeviceWork,
    decimal Installed, decimal Locked, decimal Stored, decimal WorkerMana, decimal WorkerFocus,
    decimal NextMana, decimal NextFocus, decimal ToolsPaid, decimal ChargePaid, decimal TrainingPaid, decimal ToolsUnfilled,
    int OpeningJobs, decimal Recalibrated, decimal Recharged, decimal ChargeLost);

/// <summary>不自行创造岗位、发薪或交货。只有实际购得的设备、耗材和实训进入工场。</summary>
public sealed partial class ArcanaModule : IModule
{
    private const string Tick = "Arcana.tick";
    private const int Course = 6;
    private const int Recognition = 13;

    // 只保存结转值和最新一期读数，关闭程序后可完全由同一本 Book 续算。
    private readonly struct Register(Book book, Firm firm)
    {
        private readonly string prefix = $"Arcana.{firm.C}.{firm.K}.";
        public decimal this[string field]
        {
            get => book.Get(prefix + field);
            set => book.Set(prefix + field, value);
        }
        public int Count(string field) => decimal.ToInt32(this[field]);
    }

    public static ArcanaReading Read(Book b, Firm f)
    {
        if (Trade(f.K) is not { } job || f.BaseJobs == 0) return new() { Use="无专门工序", Element="无" };
        var r = new Register(b,f);
        return new(job.Use,job.SchoolName,r.Count("eligible"),r.Count("operators"),r.Count("fitters"),
            r.Count("mentors"),r.Count("pending"),r.Count("passed"),r["practice"],r["load"],r["calibration"],
            r["running"],f.Equipment,r["fault"],r["stock"],r["offMana"],r["offFocus"],
            r["mana"],r["focus"],r["tools"],r["charge"],r["tuition"],r["toolShort"],
            r.Count("roster"),r["retest"],r["filled"],r["lost"]);
    }

    public void Step(Book b, Phase phase)
    {
        if (phase is not (Phase.Init or Phase.ArcanaPlan or Phase.ArcanaClose)) return;
        int tick = 2 * b.Month - (phase == Phase.ArcanaPlan ? 1 : 0);
        if (b.Month is < 0 or > 240 || (phase == Phase.Init) != (b.Month == 0)
            || b.Get(Tick,-1) != tick - 1)
            throw new InvalidOperationException("法术劳动的排班与收班必须各按月办理一次。");

        // 当期有货不足时轮换订货顺序，不固定由首城先拿走全部现货。
        for (int i=0; i<b.Cities.Length; i++)
        foreach (Firm f in b.Cities[(i+7*b.Month)%b.Cities.Length].Firms)
        {
            if (Trade(f.K) is not { } job || f.BaseJobs == 0 || f.Normal <= 0) continue;
            if (!job.Permitted) throw new InvalidOperationException("用途与施法对象不符。");
            var r = new Register(b,f);
            int standard = (int)Ceiling(f.BaseJobs * job.StaffShare);
            switch (phase)
            {
                case Phase.Init:
                    f.Licensed = Min(f.Jobs, standard);
                    r["pending"] = f.Licensed / 8;
                    // 在岗且有适性的可培养人数有限。岗位扩张本身不增加这批生源。
                    r["pool"] = Min(f.Jobs - f.Licensed, standard);
                    f.Equipment = .9m;
                    r["stock"] = .9m;
                    r["mana"] = r["focus"] = r["offMana"] = r["offFocus"] = 1;
                    Assign(r,f,standard);
                    break;
                case Phase.ArcanaPlan:
                    Plan(b,f,r,job,standard);
                    break;
                case Phase.ArcanaClose:
                    Close(b,f,r,job,standard);
                    break;
            }
        }
        b.Set(Tick,tick);
    }

    private static Crew Assign(Register r, Firm f, int standard)
    {
        r["roster"] = f.Jobs;
        var crew = Crew.Assign(f.Jobs,standard,f.Equipment,f.Licensed,r.Count("pending"),f.Trainees);
        r["eligible"] = crew.Eligible;
        r["operators"] = crew.Operators;
        r["fitters"] = crew.Fitters;
        r["mentors"] = crew.Mentors;
        return crew;
    }

    private static void Plan(Book b, Firm f, Register r, Process job, int standard)
    {
        // 转业先动普通岗，在岗不足时缩班。离岗人员不在目的地自动获得另一用途资格。
        f.Licensed = Min(f.Jobs,f.Licensed);
        f.Trainees = Min(f.Jobs-f.Licensed,f.Trainees);
        r["pool"] = Min(f.Jobs-f.Licensed,r.Count("pool"));
        if (f.Trainees == 0) r["practice"] = 0;
        r["pending"] = b.Month >= Recognition ? 0 : Min(r.Count("pending"),f.Licensed);
        r["passed"] = r["tools"] = r["tuition"] = r["charge"] = r["toolShort"] = r["install"] = 0;
        r["filled"] = r["lost"] = 0;
        bool active = b.Target(f.C);
        decimal pace = active ? b.Policy.Labor : 1;
        bool scheduled = f.Jobs > 0 && f.Plan > 0 && f.Stop < 1;
        // 失稳锁机。故障样本仅由同一城、行业、期号和种子给出。未复校部分逐月结转。
        if (scheduled && b.Draw(f.C,f.K,53)<.065m+.18m*f.Fatigue)
            r["fault"] = Min(f.Equipment,r["fault"]+.32m*f.Equipment);
        var crew = Assign(r,f,standard);
        var plan = scheduled ? Shift.Plan(crew,standard,f.Equipment,r["fault"],r["stock"],
            r["mana"],r["focus"],pace) : default;
        r["load"] = plan.Load;
        r["retest"] = plan.Repaired;
        r["running"] = plan.Running;
        r["calibration"] = plan.Calibration;
        f.Boost = scheduled ? Round(plan.Productivity(job,b.Calendar),8) : 1m;
    }

    // 开工只用上月结存。本期工钱由行业先结，收班再从已入库的现货补下月耗材、设备和课程。
    private static void PurchaseNext(Book b, Firm f, Register r, int standard)
    {
        bool active = b.Target(f.C);
        decimal effort = active ? b.Policy.Equipment : 1;
        decimal training = active ? b.Policy.Training : 1;

        // 工资结算后仍保护旧欠，留出三分之一额定月薪周转。只动用本企业已到账现款，每月为本工序最多花基期增加值的 3%。
        decimal budget = Max(0,Min(Book.Round(.03m*f.Normal),
            b.Balance(f.Account)-f.Arrears-Book.Round(f.BaseWage*f.Jobs/3m)));
        decimal Buy(int sector, decimal want, string field, string reason)
        {
            decimal amount = Min(budget,Book.Round(want));
            if (amount <= 0) return 0;
            var item = b.Buy(f.Account,f.C,sector,amount,reason);
            r[field] = item.Paid;
            budget -= item.Paid;
            return item.Units;
        }

        // 机具按已交货的基期物量折为相对装机。本期班次已结束，新设备与储魔均从下月可用。
        decimal unit = f.Normal*.075m;
        decimal chargeUnit = f.Normal*.0015m;
        if (f.Jobs>0 && f.Plan>0 && f.Stop<1)
        {
            decimal needed = Max(0,1.05m*f.Equipment-r["stock"]);
            decimal packs = Buy(f.K==7 ? 3 : 7,needed*chargeUnit,"charge","储魔耗材");
            r["filled"] = packs/chargeUnit;

            int eligible = r.Count("eligible");
            int room = Max(0,f.Jobs-f.Licensed-r.Count("operators")-r.Count("fitters"));
            if (f.Trainees==0 && training>0 && eligible>0 && r["pool"]>0 && room>0)
            {
                int seats = Min(Min(r.Count("pool"),room), Min(eligible,
                    (int)Ceiling(.02m*standard*training)));
                decimal tuition = Max(1m,Book.Round(f.BaseWage*.40m));
                // 预付一班实训。未凑齐一个名额的实操课时留作下一次，受供给和价款约束。
                decimal study = r["hours"] + Buy(13,Max(0,tuition*seats-r["hours"]),"tuition","用途考核与实训");
                f.Trainees = Min(seats,(int)Floor(study/tuition));
                r["hours"] = study - tuition*f.Trainees;
            }

            decimal target = Min(1.85m,1m+.48m*(effort-1m));
            decimal order = Max(0,(target-f.Equipment)*.12m+.014m*effort);
            decimal requested = Min(Min(order,.095m)*unit,f.EquipmentNeed*effort);
            decimal install = Buy(f.K==7 ? 6 : 7,requested,"tools","购置施法设备");
            r["toolShort"] = Book.Round(requested)-r["tools"];
            r["install"] = install/unit;
        }
        f.ArcaneCost = r["charge"]+r["tools"]+r["tuition"];
    }

    private static decimal Unit(decimal x) => Round(Clamp(x,0,1),8);

    private static void Close(Book b, Firm f, Register r, Process job, int standard)
    {
        // 同一个人日只计入原行业。超定额挤压余力，不把重复出力写成额外就业。
        int eligible = r.Count("eligible");
        // 按实际开机量排机手，与持证者、修配、实训合计最多占工场实到人日的 85%。
        // 工场低开工时专业岗位可以先排满；也不能在停工的日子为全员补造施法劳动。
        decimal hands = eligible + f.Trainees + r["fitters"] + Min(r["operators"],Ceiling(r["running"]*standard));
        decimal work = hands==0 || r["load"]==0 ? 0 : Clamp(.85m*f.JobDays/(24m*hands),0,1-f.Stop);
        f.MagicDays = Min(f.JobDays,Round(24m*work*(eligible-.25m*r["mentors"]),6));
        r["running"] *= work;
        r["calibration"] *= work;
        r["retest"] *= work;
        decimal wear = .002m+.012m*work;
        r["fault"] = Round(Max(0,r["fault"]-r["retest"])*(1-wear),8);
        decimal remainder = r["stock"]-r["running"];

        // 负荷按实际工作的班次累计。短时加量的消耗是凸的。下工时与下期复工前各看一遍。
        decimal burn = work*r["load"]*r["load"];
        r["offMana"] = Unit(r["mana"]-.33m*burn);
        r["offFocus"] = Unit(r["focus"]-.30m*burn);
        // 集中冲高峰的班次有一部分耗损须跨月恢复，不能用其他工种的闲班摊掉。
        decimal strain = work*Max(0,r["load"]-1);
        r["mana"] = Unit(Min(1-.38m*strain,r["offMana"]+.41m+.18m*(1-work)));
        r["focus"] = Unit(Min(1-.50m*strain,r["offFocus"]+.35m+.24m*(1-work)));
        f.Fatigue = Unit(1-.45m*r["mana"]-.55m*r["focus"]);

        // 分开带教、实操、考核和上岗。课程只按实际开工进度走，停班不发证。
        if (f.Trainees>0 && eligible>0)
        {
            r["practice"] = Round(r["practice"]+work,6);
            if (r["practice"]>=Course)
            {
                int passed = f.Trainees - f.Trainees/5;
                r["passed"] = passed;
                r["pool"] -= passed;
                f.Licensed += passed;
                f.Trainees = 0;
                r["practice"] = 0;
            }
        }
        PurchaseNext(b,f,r,standard);
        f.Equipment = Round(f.Equipment*(1-wear)+r["install"],8);
        // 有限容积。旧储量按月损耗，过量到货无法保存；已支付的货款不退回。
        r["stock"] = Min(f.Equipment*1.15m, remainder*.99m+r["filled"]);
        r["lost"] = remainder+r["filled"]-r["stock"];
        if (f.Licensed+f.Trainees>f.Jobs || f.MagicDays>f.JobDays ||
            r["pool"]<f.Trainees || r["fault"]>f.Equipment || r["running"]<0 || remainder<0 || r["lost"]<0)
            throw new InvalidOperationException("法术工序跨月账失衡。");

        // 只取匿名班组样本。不指定人物知情，不生成委托、罢工、伤亡或政治倾向。
        if (f.K==6 && f.C==b.Policy.Target && f.MagicDays>0)
        {
            b.Note(f.C,f.K,"施法班组·下工自述",
                FormattableString.Invariant($"{job.Use}。下工时魔力还剩 {r["offMana"]:P1}，心力还剩 {r["offFocus"]:P1}。"));
            if (b.Target(f.C) || b.Month==b.Policy.Start+b.Policy.Duration)
                b.Note(f.C,f.K,"工场·校准簿",
                    FormattableString.Invariant($"本月可用持证者 {eligible} 人，机手 {r["operators"]} 人，修配工 {r["fitters"]} 人。本月考核通过 {r["passed"]} 人，下期可用。下期魔力 {r["mana"]:P1}，心力 {r["focus"]:P1}。"));
        }
    }
}
