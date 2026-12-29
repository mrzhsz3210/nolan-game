namespace Nolan.EmpireEconomy;

// 这张表只列本实验实际安排的主工序。用途证书随工序，不能按“同元素”通用。
public sealed partial class ArcanaModule
{
    private enum Element { Nature, Water, Fire, Decay }
    private enum Target { Seedlings, LivingWeeds, Water, Material, Patient }
    private readonly record struct Process(string Use, Element School, Target Object,
        decimal StaffShare, decimal Share)
    {
        public string SchoolName => School switch
        {
            Element.Nature => "自然", Element.Water => "水",
            Element.Fire => "火", Element.Decay => "常规凋亡",
            _ => throw new ArgumentOutOfRangeException()
        };
        public bool Permitted => (School, Object) switch
        {
            (Element.Nature, Target.Seedlings or Target.Patient) => true,
            (Element.Water, Target.Water) => true,
            (Element.Fire, Target.Material) => true,
            (Element.Decay, Target.LivingWeeds) => true,
            _ => false
        };
    }

    // 下标与第 21 章相差一。StaffShare 是基准岗位比例，Share 是受该工序制约的产能份额。
    private static Process? Trade(int k) => k switch
    {
        0 => new("育苗促长", Element.Nature, Target.Seedlings, .027m, .13m),
        1 => new("畜场供水", Element.Water, Target.Water, .018m, .09m),
        2 => new("苗圃活草清除", Element.Decay, Target.LivingWeeds, .021m, .10m),
        3 => new("矿井排水", Element.Water, Target.Water, .032m, .15m),
        4 => new("磨坊调水", Element.Water, Target.Water, .039m, .16m),
        5 => new("窑炉烧制", Element.Fire, Target.Material, .044m, .17m),
        6 => new("水相术设备检修", Element.Water, Target.Water, .065m, .25m),
        7 => new("术器热加工", Element.Fire, Target.Material, .092m, .24m),
        8 => new("工地排水", Element.Water, Target.Water, .024m, .12m),
        12 => new("灶间供热", Element.Fire, Target.Material, .015m, .08m),
        13 => new("临床辅助修复", Element.Nature, Target.Patient, .042m, .14m),
        _ => null
    };

    // 岗位和技术量均取本行业存量。外城证书属于已经在此就业的人，开局即计入持证总数。
    private readonly record struct Crew(int Eligible, int Operators, int Fitters, int Mentors)
    {
        public static Crew Assign(int jobs, int standard, decimal installed, int licensed, int pending, int learners)
        {
            if (pending < 0 || pending > licensed || learners < 0 || licensed + learners > jobs)
                throw new InvalidOperationException("施法、带教与学徒岗位超出在岗名册。");
            int eligible = licensed - pending;
            // 师傅带四名学徒用本人一部分班次，机手和修配工来自其余在岗者。
            int available = jobs - licensed - learners;
            int posts = (int)Math.Ceiling(standard * installed);
            int fitters = Math.Min(available, (posts + 2) / 3);
            int operators = Math.Min(available - fitters, posts);
            return new(eligible, operators, fitters, Math.Min(eligible, (learners + 3) / 4));
        }
    }

    // 按基期持证班组一个常月的服务量归一。精度与心力影响合格率，魔力决定可维持的输出。
    private readonly record struct Shift(decimal Load, decimal Repaired, decimal Running,
        decimal Calibration, decimal Direct, decimal Quality)
    {
        public static Shift Plan(Crew crew, int standard, decimal equipment, decimal fault,
            decimal stored, decimal mana, decimal focus, decimal pace)
        {
            if (crew.Eligible == 0) return default;
            decimal hands = (crew.Eligible - .25m * crew.Mentors) / standard;
            // 工具与多人分班只能摊薄超额定额，不能替人恢复储量。
            decimal equipped = Math.Min(Math.Min(equipment-fault,stored), (decimal)crew.Operators/standard);
            decimal spread = Math.Max(1m, .65m * hands + .35m * equipped);
            decimal requested = Math.Min(1m,pace) + Math.Max(0, pace-1) / spread;
            decimal load = Math.Min(requested, Math.Min(mana / .52m, focus / .46m));
            decimal capacity = hands * load * (.46m + .54m * mana);
            decimal quality = .48m + .52m * focus;
            // 修配工先修泵管，持证人员再复校。只有恢复稳定的部分才能连同完好设备开机。
            decimal mended = Math.Min(fault, 2m * crew.Fitters / standard);
            decimal checkedUnits = Math.Min(mended, capacity / .75m);
            decimal retest = checkedUnits * .75m;
            decimal ready = Math.Min(equipment - fault + checkedUnits, stored);
            decimal staffed = Math.Min(ready, (decimal)crew.Operators / standard);
            decimal running = Math.Min(staffed, Math.Max(0,capacity-retest) / .22m);
            decimal calibration = retest + .22m * running;
            decimal direct = Math.Max(0, capacity - calibration);
            return new(load, checkedUnits, running, calibration, direct, quality);
        }

        public decimal Productivity(Process job, int month)
        {
            // 育苗、抚育在休季只占少数工时。这里改变在制工作能力，不生成粮食或上市量。
            decimal season = job.Object is Target.Seedlings or Target.LivingWeeds
                && (month < 3 || month > 9) ? .25m : 1m;
            decimal accepted = Math.Min(1.9m, (.76m * Direct + .58m * Running) * Quality);
            return 1m + job.Share * season * (accepted - 1m);
        }
    }
}
