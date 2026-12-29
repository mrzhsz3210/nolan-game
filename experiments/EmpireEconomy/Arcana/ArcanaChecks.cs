namespace Nolan.EmpireEconomy;

// 少量受控反例，无需其他模块。只给一次性的测试簿设置买卖双方和可交付量。
public sealed partial class ArcanaModule
{
    private static void Require(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException("法术劳动自检失败 · "+name);
    }

    private static Book Bench(Policy p, int k=6, decimal funds=1_000_000, int? only=null, decimal price=1)
    {
        var f = new Firm { K=k, C=0, Jobs=2000, BaseJobs=2000, BaseWage=12, Normal=40000, EquipmentNeed=1200 };
        var b = new Book { Policy=p, Cities=[new Town { Firms=[f] }] };
        b.Cash[f.Account] = funds;
        b.Market = (payer,city,product,want,reason) =>
        {
            // 给定报价，或只剩指定的一类供货。供货者与买方始终不同。
            decimal paid = only==null || product==only
                ? b.Pay(payer,Acct.Firm(1,product),want,reason) : 0;
            return new(want,paid,paid/price);
        };
        new ArcanaModule().Step(b,Phase.Init);
        Require(b.Balance(f.Account)==funds && b.Payments.Count==0,"建账不收费");
        return b;
    }

    private static Firm Plant(Book b) => b.Cities[0].Firms[0];

    private static ArcanaReading RunOne(Book b, decimal attendance=1m, bool schedule=true)
    {
        var f = Plant(b);
        ++b.Month;
        b.Notices.Clear();
        b.Payments.Clear();
        f.Plan = schedule ? 60000 : 0;
        f.MagicDays = f.JobDays = f.ArcaneCost = 0;
        f.Boost = 1;
        decimal balance = b.Balance(f.Account);
        int before = f.Licensed;
        decimal previousStock = Read(b,f).Stored;
        // 两个阶段可在两个不同对象执行，不依赖隐含缓存。
        new ArcanaModule().Step(b,Phase.ArcanaPlan);
        Require(f.Licensed==before,"入学或互认不能新发证");
        f.JobDays = schedule ? 24*f.Jobs*attendance : 0;
        new ArcanaModule().Step(b,Phase.ArcanaClose);
        var z = Read(b,f);
        Require(f.Licensed==before+z.Qualified && f.Jobs==2000,"培训只改变资格");
        Require(z.Eligible+z.PendingRecognition==before && z.Mentors<=z.Eligible &&
            f.Licensed+f.Trainees+z.Operators+z.Fitters<=f.Jobs,"岗位守恒");
        Require(z.OpeningJobs==(Trade(f.K)==null ? 0 : f.Jobs) && z.Calibration+.0000001m>=.22m*z.DeviceWork &&
            z.DeviceWork<=previousStock && z.ChargeLost>=0 && z.Stored>=0 &&
            Math.Abs(previousStock+z.Recharged-z.DeviceWork-z.ChargeLost-z.Stored)<.0000001m,"校准及储魔收支");
        Require(f.MagicDays>=0 && f.MagicDays<=f.JobDays && f.MagicDays<=24*z.Eligible,"人日来源");
        Require(z.WorkerMana is >=0 and <=1 && z.WorkerFocus is >=0 and <=1 &&
            z.NextMana>=z.WorkerMana && z.NextFocus>=z.WorkerFocus && f.Fatigue is >=0 and <=1,"恢复边界");
        Require(f.ArcaneCost==balance-b.Balance(f.Account) && f.ArcaneCost==b.Payments.Sum(x=>x.Amount)
            && f.ArcaneCost==z.ToolsPaid+z.ChargePaid+z.TrainingPaid &&
            b.Payments.All(x=>x.From==f.Account && x.To!=Acct.Outside && x.To!=Acct.Home(0)), "只记实付");
        return z;
    }

    public void Check()
    {
        var rules = Enumerable.Range(0,16).Select(Trade).OfType<Process>().ToArray();
        Require(rules.All(x=>x.Permitted) && rules.Select(x=>x.School).Distinct().Count()==4,"四系与施用对象");
        var weed = Trade(2)!.Value;
        Require(weed.School==Element.Decay && !(weed with { Object=Target.Material }).Permitted &&
            !(weed with { Object=Target.Water }).Permitted && !(weed with { School=(Element)99 }).Permitted,
            "常规凋亡仅限活草，拒绝民用清单之外的术式");
        Require(Trade(11)==null && Trade(6)!.Value.Use!=Trade(4)!.Value.Use, "用途不混用");
        var normal = new Policy { Start=1, Duration=240, Target=0, Training=0 };
        foreach (int k in new[]{0,2,5,6,7,13})
        {
            var cell = Bench(normal,k);
            Require(RunOne(cell).DeviceWork>0 && Plant(cell).MagicDays>0,"本行业有实际施法劳动");
        }
        var plain = Bench(normal,11);
        RunOne(plain);
        Require(Plant(plain) is { Boost:1, MagicDays:0, ArcaneCost:0, Licensed:0 },"金融不套用施法生产率");
        var no = Bench(normal);
        Plant(no).Licensed=0;
        Plant(no).EquipmentNeed=0; // 隔离存量机具，未开机的新增设备不混入旧故障。
        var disabled = new Register(no,Plant(no));
        disabled["fault"] = Plant(no).Equipment;
        var zero = RunOne(no);
        Require(zero.DeviceWork==0 && zero.Calibration==0 && zero.Recalibrated==0 && zero.Locked==zero.Installed && Plant(no).MagicDays==0,"无证不得开机");
        var crew = new Crew(10,12,4,0);
        Shift Repair(Crew who) => Shift.Plan(who,10,1,1,1,1,1,1);
        Require(Repair(crew).Repaired>0 && Repair(crew).Running>0 &&
            Repair(crew with { Fitters=0 }).Running==0 && Repair(crew with { Operators=0 }).Running==0 &&
            Repair(crew with { Eligible=0 }).Repaired==0,"故障、检修、复校各有分工");

        var broke=Bench(normal,funds:0);
        var first=RunOne(broke);
        var dry=RunOne(broke);
        Require(first.DeviceWork>0 && dry.DeviceWork==0 && dry.ToolsUnfilled>0 && Plant(broke).ArcaneCost==0,
            "旧储量可用一次，缺钱不再补充");
        var empty=Bench(normal with { Training=3 },only:9);
        RunOne(empty);
        Require(RunOne(empty).DeviceWork==0 && Plant(empty).Trainees==0 && Plant(empty).ArcaneCost==0,
            "有钱无货不充能、不送训");
        var atPar=Bench(normal);
        var dear=Bench(normal,price:2);
        var p=RunOne(atPar);
        var q=RunOne(dear);
        Require(p.ToolsPaid==q.ToolsPaid && p.ChargePaid==q.ChargePaid &&
            p.Installed>q.Installed && p.Recharged==2*q.Recharged &&
            RunOne(atPar).DeviceWork>RunOne(dear).DeviceWork,"同款不同价按到货量安装和充能");
        var noOrder=Bench(normal);
        Plant(noOrder).EquipmentNeed=0;
        Require(RunOne(noOrder).ToolsPaid==0,"没有设备需求不采买机具");
        var stopped=Bench(normal);
        Plant(stopped).Stop=.5m;
        var half=RunOne(stopped,.5m);
        Require(Plant(stopped).MagicDays==12*half.Eligible && half.WorkerMana>.67m,"半月停工只扣一次");
        var scarce=Bench(normal);
        var shortWeek=RunOne(scarce,.01m);
        Require(Plant(scarce).MagicDays<Plant(scarce).JobDays && shortWeek.DeviceWork<first.DeviceWork,
            "缺班不补造施法或设备使用");
        var local=Bench(normal);
        var old=RunOne(local);
        for (int i=2;i<=12;i++) RunOne(local);
        var licensed=Plant(local).Licensed;
        var recognized=RunOne(local);
        Require(old.PendingRecognition>0 && recognized.Eligible==licensed && recognized.PendingRecognition==0 &&
            Plant(local).Licensed==licensed,"核验外地证书只开放已有资格");

        var trained=Bench(normal with { Training=3 });
        var opening=Plant(trained).Licensed;
        Require(RunOne(trained).TrainingPaid>0 && Plant(trained).Trainees>0,"实训实际入班");
        for(int m=2;m<=6;m++) RunOne(trained);
        var idle=RunOne(trained,0);
        Require(idle.Practice==5 && Plant(trained).Licensed==opening && idle.DeviceWork==0,"未出勤不计课时");
        var exam=RunOne(trained);
        Require(exam.Qualified>0 && exam.Eligible==old.Eligible &&
            RunOne(trained).Eligible==old.Eligible+exam.Qualified,"考核合格后下月才可独立当班");

        var slow=Bench(normal);
        var fast=Bench(normal with { Labor=1.45m, Duration=1 });
        var a=RunOne(slow);
        var b=RunOne(fast);
        Require(Plant(fast).Boost>Plant(slow).Boost && b.WorkerMana<a.WorkerMana &&
            b.WorkerFocus<a.WorkerFocus && Plant(fast).Fatigue>0,"抢产与下工余力");
        RunOne(slow);
        RunOne(fast);
        Require(Plant(fast).Boost<Plant(slow).Boost,"上期透支限制下期合格产量");
        var rested=RunOne(fast,schedule:false);
        Require(rested.NextFocus==1 && rested.NextMana==1 && Plant(fast).MagicDays==0,"休息恢复");

        var reference=Bench(normal);
        var machines=Bench(normal with { Equipment=2.5m });
        var school=Bench(normal with { Training=2.5m });
        decimal ra=0,ma=0,sa=0;
        for(int m=1;m<=240;m++)
        {
            RunOne(reference); RunOne(machines); RunOne(school);
            if(m==1) Require(Plant(machines).Boost==Plant(reference).Boost,"购入当月不先投产");
            if(m>12) { ra+=Plant(reference).Boost; ma+=Plant(machines).Boost; sa+=Plant(school).Boost; }
        }
        Require(ma>ra && sa>ra && Plant(school).Licensed>Plant(reference).Licensed,"长期设备与培养效果");
        var payments=reference.Payments.Count;
        bool duplicate=false;
        try { Step(reference,Phase.ArcanaClose); }
        catch(InvalidOperationException) { duplicate=true; }
        Require(duplicate && reference.Payments.Count==payments,"重复收班须拒绝");
    }
}
