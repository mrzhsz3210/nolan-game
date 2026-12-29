using System.Diagnostics;
using System.Text.Json;

namespace Nolan.EmpireEconomy.Desk;

internal static class Checks
{
    static void Require(bool ok,string reason)
    {
        if (!ok) throw new InvalidOperationException(reason);
    }

    public static void Run()
    {
        var clock=Stopwatch.StartNew();
        var plan=Presets.All["equipment"];
        var reference=new NationalEngine(Presets.All["base"] with{ Seed=plan.Seed });
        var trial=new NationalEngine(plan);
        decimal bank=trial.Snapshot().Balance(Acct.Bank), treasury=trial.Snapshot().Balance(Acct.Central);
        var evidence=new List<Extract>();
        bool separated=false;
        for(int t=1;t<=Leaf.Months;t++)
        {
            var first=reference.Advance(t);
            var second=trial.Advance(t);
            var a=Leaf.Close(first);
            var b=Leaf.Close(second);
            foreach(var (view,source) in new[]{(a,first),(b,second)})
            {
                Require(view.At("restricted")==source.Get("Fiscal.C.Restricted") &&
                    view.At("restricted")>=0 && view.At("otherCash")>=0 &&
                    view.At("restricted")+view.At("otherCash")==source.Balance(Acct.Central),"国库现金拆分不符");
            }
            Require(a.Month==t && b.Month==t && first.Policy.Seed==second.Policy.Seed,"月份或种子不符");
            if (t<plan.Start) Require(Json(a)==Json(b),"条件生效前不应分叉");
            else separated |= a.At("cost")!=b.At("cost") || a.At("magic")!=b.At("magic");
            if (t is 1 or 37 or 120 or 240)
            {
                var packed=Json(b);
                Require(packed==Json(Leaf.Close(trial.Snapshot())) && trial.ClosedThrough==t,"重新查阅改变账目");
                Console.WriteLine($"月 {t} · 单月 {packed.Length:N0} 字符 · 乙实际增加值 {b.At("real"):N2}，施法工日 {b.At("magic"):N2}");
            }
            evidence.Add(Extract.From(second));
            Require(bank+b.At("bankIn")-b.At("bankOut")==b.At("bankCash"),"银行现金不能对平");
            Require(treasury+b.At("treasuryIn")-b.At("treasuryOut")==b.At("treasury"),"国库现金不能对平");
            bank=b.At("bankCash");
            treasury=b.At("treasury");
            Require(b.At("assets")-b.At("loss")-b.At("deposit")-b.At("saverDue")==b.At("capital"),"银行资产与负债不平");
            Require(b.At("payout")<=b.At("limit") && b.At("limit")<=b.At("request"),"申请、审批与实放次序");
            Require(b.At("payout")==second.State.LoanFlow && b.At("imports")==b.Values["routes"].Sum() &&
                b.At("imports")==b.At("exports"), "城际或信贷合计不符");
            Require(b.At("aid")==b.At("localAid") && b.At("centralAid")>=0 && b.At("townAid")>=0,"救济归属");
            Require(b.At("magic")<=b.At("days") && b.At("wages")==second.Cities.Sum(c=>c.Firms.Sum(f=>f.Wages)),"工日与工资");
            decimal power=0, count=0;
            foreach (var c in second.Cities)
            {
                Require(c.Firms.Sum(f=>f.Real)==b.At("real",1+c.Id),"城市小计");
                foreach(var f in c.Firms)
                {
                    int i=Leaf.Cell(f.C,f.K);
                    var r=ArcanaModule.Read(second,f);
                    power+=r.NextFocus*100*r.Eligible;
                    count+=r.Eligible;
                    Require(f.Real==b.At("real",i) && r.WorkerMana*100==b.At("mana",i) &&
                        r.NextFocus*100==b.At("nextFocus",i) && r.Qualified==b.At("qualified",i),"城业交叉或恢复量有误");
                }
            }
            Require(count>0 && decimal.Round(power/count,8)==b.At("nextFocus"),"全国恢复应按排班人手加权");
            for(int k=0;k<Leaf.Trades;k++)
                Require(second.Cities.Sum(c=>c.Firms[k].Real)==b.At("real",Leaf.FirstTrade+k),"行业小计");
        }
        Require(separated,"购机对照未出现分叉");
        Letter Read(int m,int r)=>Letter.Read(evidence,m,r);
        Require(Read(1,1).Title.Contains("以前") && Read(2,1).Body[0].Contains("月底已取得"),"敕令窗口");
        Require(Read(103,0).Title=="仅供回看" && Read(103,1).Title=="仅供回看","交接窗口");
        Require(Read(6,3).Source.Contains("前史") && Read(6,4).Source.Contains("前史"),"前史");
        Require(Read(7,3).Name=="温特" && Read(7,4).Body[0].Contains("基期值") && evidence[5].ElmFood>0,"温特家");
        Require(Read(8,2).Body[0].Contains(evidence[6].ForgeDays.ToString("N2")),"来报错期");
        for(int r=0;r<5;r++)
        {
            var html=Read(118,r).Page("");
            Require(!html.Contains("<script") && !html.Contains("seed") && !html.Contains("values"),"阅件不得包含底账");
            try { Read(119,r); throw new InvalidOperationException("研究期仍有人物来报"); }
            catch(ArgumentOutOfRangeException) { }
        }
        Console.WriteLine($"PASS · 同种子双局共 480 张月表、城业交叉、银行与财政、施法读数、重读及五人边界。耗时 {clock.Elapsed.TotalSeconds:F1} 秒");
    }

    static string Json(Leaf leaf)=>JsonSerializer.Serialize(leaf);
}
