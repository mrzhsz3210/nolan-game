using Nolan.Core.Chance;
using Nolan.Core.Winter.Politics;
using static Nolan.Core.Winter.Politics.WinterPoliticsData;
using static Nolan.Core.Winter.Politics.PolicyProgram;

namespace Nolan.Core.Winter.Politics
{
    public static partial class WinterCabinet
    {
        // 本次对照只对已经完结的冬赈卷开放。跳过中间年表，不生成跨年选举或预算。
        internal static RoyalPolitics ProjectDeparture(CabinetInput input,TransferView succession,Transition course)
        {
            var today = Epoch.AddDays(input.Day);
            var (book, current, _) = Parliament(input, today, Policies(input, today), out _);
            var start = new DateOnly(1036, 12, 1);
            var minute = (start.DayNumber - Epoch.DayNumber) * Day+21*60;
            var trunk=new Focus("trunk", "冬季干线",120*Day) { Requires=[Shipping.Id] };
            var cache=new Focus("cache", "沿线储备",90*Day) { Requires=[Storage.Id] };
            var plan=current.Spend(input.OtherCosts);
            if(course.Frozen is {} old)
            {
                // 取回档案官签收第二件文书那一刻的两个旧槽，原槽直到交接也没有复工。
                plan=plan.AdvanceTo(old.TakenOver).Start(trunk).Start(cache)
                    .ChangeWorkByEvent(trunk.Id,old.FirstMinutes).ChangeWorkByEvent(cache.Id,old.SecondMinutes)
                    .PauseByEvent(trunk.Id,true).PauseByEvent(cache.Id,true);
                if(course.WithdrawnAt!=null)plan=plan.ChangeMandate(false,true);
            }
            else
            {
                if(course.WithdrawnAt is long at)plan=plan.AdvanceTo(at).ChangeMandate(false,true);
                plan=plan.AdvanceTo(minute).Start(trunk);
                if(plan.Authorized)plan=plan.Start(cache);
            }
            plan=plan.AdvanceTo(minute + 10*Day);
            // 真正退位国策承接当时的积案和政治责任。原树在签署至登记间不复工。
            var burden=WinterPressure.BeforeSignature(course);
            plan=plan.ReassignWork("transfer",burden.Duties);
            plan=plan.StressEvent("last-month",burden.Value-plan.Stress);
            var court = new RoyalPolitics(plan,book.Advance(start.AddDays(10)),new ChanceSession(2).Capture(),CityCouncils);
            // 场景给出的最终事件与继位事实独立于任何法定行政职位。
            if(!succession.HandedOver || succession.Deed.Effective is not {} moment)
                throw new InvalidOperationException("手续未齐，不得提前交接。");
            var transferred=court.Abdicate(finalEvent:true, succession:true, duration:moment-plan.Minute);
            if (transferred.Program.Stress!=0 || !succession.PressureEnded)
                throw new InvalidOperationException("交接后仍保留御前责任。");
            return transferred;
        }
    }
}

namespace Nolan.Core.Winter
{
    public sealed record Departure(DateOnly On, bool CanGovern, bool Succeeded, decimal PrimaryDays,
        decimal SecondaryDays, PlanBoard Archive, TransferView Succession);

    public sealed partial class WinterSession
    {
        public Departure? Farewell(bool late=false,Transition? course=null)
        {
            if(Active!=null || !IsDone(Role.Oswin))return null;
            var past = _save.Finished.Single(p=>p.Role==Role.Oswin);
            var facts = Facts(past);
            var sheet=WinterTransfer.Sample(late);
            var history=(course??WinterTransfer.Original) with {Late=late};
            var transfer=WinterTransfer.Read(history,sheet.Effective!.Value,sheet);
            var result = WinterCabinet.ProjectDeparture(facts.Agenda,transfer,history);
            var progress = result.Program;
            var left=progress.Primary!;
            var right=progress.Secondary;
            bool frozen=history.Frozen!=null;
            bool lost=history.WithdrawnAt!=null;
            var tiles=WinterReading.Plan(facts).Tiles.Select(t=>
            {
                var slot = t.Title==left.Focus.Name?left:t.Title==right?.Focus.Name?right:null;
                bool barred=t.Title=="沿线储备" && lost;
                string detail=barred && slot==null?"听证前已失去主持权，次槽停用。本项未开办。"+t.Detail:
                    slot==null?t.Detail:$"{(frozen?"沿用旧卷":"交接时")}已完成 {slot.CompletedDays:0.###} / {slot.Focus.WorkMinutes/Day} 日，进度封存。"+t.Detail;
                return t with {State=barred?"停用":slot==null?t.State:frozen?"冻结":$"{slot.CompletedDays}/{slot.Focus.WorkMinutes/Day}",
                    Detail=detail,Paper=null,Current=false};
            }).ToArray();
            var board=new PlanBoard(tiles, ["原首槽    ·    封存", left.Focus.Name,lost?"原次槽    ·    停用":"原次槽    ·    封存",
                right?.Focus.Name??"没有新开国策"],
                frozen?"两令到齐时的工日仍在。和解后未复工。":lost?"听证前全撤敕令，次槽不再启用。":"两项进度保留在交接日。奥斯温不再办理国事。");
            return new(result.Parliament.Today, result.CanGovern,
                result.AbdicationDone && result.Princess==ExecutivePower.Sovereign,
                left.CompletedDays,right?.CompletedDays??0,board,transfer);
        }
    }
}
