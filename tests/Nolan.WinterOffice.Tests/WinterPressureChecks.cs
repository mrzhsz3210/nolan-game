using Nolan.Core.Winter;
using Nolan.Core.Winter.Politics;
using static Nolan.Core.Winter.WinterTransfer;
using static Nolan.Core.Winter.WinterPressure;
using static Nolan.Core.Winter.Politics.WinterPoliticsData;

internal static partial class Program
{
    private static void PressureLimits()
    {
        var a=Study(0);
        var first=a.Rest("one");
        var second=first.Rest("two");
        Check(a.Value==82 && first.Value==75 && second.Value==75);
        Check(ReferenceEquals(first,first.Rest("one")));
        var month=second.AdvanceTo(30L*1440);
        Check(month.HighDays==30 && month.Value==75 && month.Limit.Floor==75 && month.History.Length==3);
        Check(month.Limit.Hint.Contains("绝对优势") && month.Limit.Hint.Contains("卸任"));
        var b=Study(1);
        Check(b.Value==82 && b.Limit.Floor==56 && b.Rest("one").Value==70);
        var relaxed=b.Rest("one").Rest("two");
        Check(relaxed.Value==58 && relaxed.Rest("three").Value==56);
        var handover=relaxed.Delegate(true);
        Check(handover.Limit.Floor==40 && handover.Value==50 && !handover.CanDelegate);
        Check(handover.Delegate(true).History.SequenceEqual(handover.History));
        Throws<InvalidOperationException>(()=>relaxed.Delegate(false));
        Check(month.Delegate(true).Value==75);
        var eased=month.ChangeWork("released",b.Duties);
        Check(eased.Value==75 && eased.Limit.Floor==56 && eased.Rest("again").Value==63);
        Check(eased.Rest("again").HighDays==0 && !eased.Rest("again").Insomnia);
        Throws<ArgumentOutOfRangeException>(()=>month.AdvanceTo(1));
    }

    private static void PressureOffice()
    {
        var competent=Study(2);
        var backlog=Study(3);
        Check(competent.Duties.Cases==backlog.Duties.Cases && competent.Duties.Work<backlog.Duties.Work);
        Check(competent.Limit.Floor<backlog.Limit.Floor && competent.Value==backlog.Value);
        var better=backlog.ChangeWork("office",competent.Duties);
        Check(better.Limit==competent.Limit && better.Value==backlog.Value);
        var opening=new PolicyProgram(Rates);
        Check(opening.PressureLimit.Floor==72 && opening.Stress==96);
        var cabinet=opening.CompleteByEvent(Mandate);
        Check(cabinet.PressureLimit.Floor==24 && cabinet.Stress==40);
        var transferred=cabinet.Delegate("yard",true);
        Check(transferred.PressureLimit.Floor==12 && transferred.Stress==32);
        Check(transferred.Delegate("yard",true).StressHistory.Length==2);
        Check(transferred.StressEvent("rest",-100).Stress==12);
        var reclaimed=transferred.ChangeMandate(false,true);
        Check(reclaimed.Stress==32 && reclaimed.PressureLimit.Floor==12);
        var good=reclaimed.ReassignWork("actual",competent.Duties);
        var poor=reclaimed.ReassignWork("actual",backlog.Duties);
        Check(good.Stress==competent.Limit.Floor && poor.Stress==backlog.Limit.Floor);
        Check(good.ReassignWork("actual",backlog.Duties).Stress==good.Stress);
        Check(poor.StressEvent("rest",-100).Stress==poor.Stress);
    }

    private static void PressureDuration()
    {
        foreach(int example in new[]{0,4})
        {
            var course=Original with {Balance=Example(example)};
            var burden=BeforeSignature(course);
            Check(course.Voluntary && burden.Limit.Floor>=75 && burden.HighDays>=30);
            Check(burden.Fatigue && burden.Insomnia && burden.Efficiency<100 && burden.ReviewMinutes(60)>60);
            Check(burden.Rest("a").Rest("b").Value>=75);
            Check(example==0?!burden.Duties.InCrisis:burden.Duties.InCrisis);
        }
        var mild=BeforeSignature(Original with {Balance=Example(5)});
        Check(mild.Limit.Floor==56 && mild.HighDays==0 && !mild.Insomnia);
        var immediate=Study(0).Setback("one").Setback("two");
        Check(immediate.Value==100 && !immediate.Retired && immediate.HighDays==0);
        Check(immediate.Setback("two")==immediate);
        var sustained=immediate.AdvanceTo(40*1440);
        var steady=Study(0).Rest("a").AdvanceTo(40*1440);
        Check(sustained.Efficiency<steady.Efficiency && sustained.Risk!=steady.Risk);
        Check(!sustained.Retired && sustained.Value==100 && sustained.Limit.Floor==75);
    }

    private static void FinalPosition()
    {
        Check(Example(0).Absolute && !Example(0).Close && Example(0).Voluntary(false));
        Check(!Example(1).Close && !Example(1).Voluntary(true));
        Check(Example(2).Close && Example(3).Close && Example(2).Voluntary(false) && !Example(3).Voluntary(false));
        Check(Example(2).Voluntary(true) && Example(3).Voluntary(true));
        Check((Example(2) with {CrownCities=0,PrincessCities=20,Chamber=0,Institutions=0}).Close);
        Check((Example(2) with {CrownCities=20,PrincessCities=0}).Close);
        foreach(int which in new[]{2,3})
        {
            var trial=Original with {Balance=Example(which)};
            var start=DeedSequence.Begin(trial,Role.Oswin);
            Check(start.Stage=="north" && !start.InForce && !start.CanSkip);
            Throws<InvalidOperationException>(()=>start.Next("skip"));
            var waiting=start.Next("read");
            Check(waiting.Stage=="initiative" && !waiting.InForce);
            Throws<InvalidOperationException>(()=>waiting.Next("read"));
            var volunteer=waiting.Next("offer");
            Check(volunteer.Stage=="free" && volunteer.Course.Offered==true);
            Check(waiting.Next("wait").Stage==(which==2?"free":"pressed"));
            Check(DeedSequence.Begin(volunteer.Course,Role.Ilena).Next("read").Stage=="free");
            Check(DeedSequence.Begin(trial,Role.Ilena).Next("read").Stage==(which==2?"free":"pressed"));
            Check(start.Course.Balance==volunteer.Course.Balance);
        }
    }

    private static void PressureHandover()
    {
        foreach(int sample in new[]{0,1})
        foreach(bool late in new[]{false,true})
        foreach(bool lost in new[]{false,true})
        foreach(Role role in new[]{Role.Oswin,Role.Ilena})
        {
            var trial=Original with { Balance=Example(sample) with { Shared=true }, Late=late,
                Prior=lost?PreviousPower.Withdrawn:PreviousPower.Limited };
            var first=DeedSequence.Begin(trial,role);
            var stage=first.Next("read");
            Check(stage.Stage==(sample==0?"free":"pressed") && stage.Course==first.Course);
            var draft=stage.Next("read");
            Check(draft.Stage=="deed" && draft.State.OswinActs && !draft.InForce);
            var signed=draft.Next("read");
            Check(signed is { InForce:true,CanSkip:true } && !signed.State.OswinActs && !signed.State.IlenaActs);
            Check(!signed.State.PressureEnded && signed.Special=="" && signed.State.Pressure>0);
            Throws<InvalidOperationException>(()=>signed.Next("offer"));
            var sequence=signed.Next("read");
            Check(sequence.State.Minute==Time(20,31) && sequence.State.Deed.Binding==null);
            while(!sequence.State.HandedOver)
            {
                Check(sequence.State.Pressure>0 && sequence.State.PressureFloor>0 && sequence.Special=="");
                Check(sequence.State.Burden.History.SequenceEqual(signed.State.Burden.History));
                sequence=sequence.Next("read");
            }
            var result=sequence.State;
            Check(result.Minute==(late?Time(21,10):Time(21)) && result.PersonalRetirement);
            Check(result.Burden.Retired && result.Pressure==0 && result.PressureFloor==0);
            Check(result.Burden.History.Count(e=>e.Id=="discharge")==1 && result.Burden.History[^1].Before>0);
            Check(result.Burden.Settle(result.Deed)==result.Burden);
            Throws<InvalidOperationException>(()=>result.Burden.Rest("late"));
            Check(result.RetainsEligibility!=lost && !result.InNameOnly);
            var skip=signed.Next("skip");
            Check(skip.State.Minute==result.Minute && skip.State.Burden.History.SequenceEqual(result.Burden.History));
            var final=sequence.Next("read");
            Check((final.Stage=="common")==!lost);
            if(!lost)final=final.Next("read");
            Check(final.Special==(role==Role.Oswin?"奥斯温·维萨尔的压力永久为0":"伊蕾娜·维萨尔接掌国玺，从此亲行皇帝职权。"));
            Check(final.Next("read").Done);
            Throws<InvalidOperationException>(()=>final.Next("read").Next("read"));
        }
        Throws<ArgumentException>(()=>DeedSequence.Begin(Original,Role.Karla));
    }

    private static void PressureDocket()
    {
        foreach(var route in new[]{"file","seal sign first second accord list finish report"})
        {
            var path=new HearingPath(new(),Role.Oswin).Prepare(true,false);
            while(path.Phase<5)path=path.Step();
            path=path.Sign(route=="file"?"court":"house");
            while(path.Phase<14)path=path.Step();
            foreach(string id in (route+" transfer investigate publish propose vote defer").Split(' '))
            {
                if(path.WaitingForTerms)path=path.Entrust(Role.Oswin).LocalAct("terms");
                var owner=path.Cabinet().RequiredRole(id);
                if(owner!="Either")path=path.Entrust(Enum.Parse<Role>(owner));
                path=path.Act(id);
            }
            var prior=path.Cabinet();
            var course=WinterPressure.FinalCourse(path,path.Succession());
            var page=DeedSequence.Begin(course,Role.Oswin);
            Check(page.Stage=="north" && course.Balance!.Shared==prior.Frozen && page.Ruptured==prior.Ruptured);
            var view=page.Next("read");
            Check(view.Stage is "free" or "pressed" or "initiative");
            var after=path.Cabinet();
            Check(view.Ruptured && after.Ruptured==prior.Ruptured && after.Settled==prior.Settled);
            Check(after.Cash==prior.Cash && after.RailwayDays==prior.RailwayDays && after.Salaries==prior.Salaries);
            Check(after.PrimaryDays==prior.PrimaryDays && after.SecondaryDays==prior.SecondaryDays);
            var played=path.Entrust(Role.Ilena).RecordAccession();
            Check(played.Campaign.Acceded && !played.Campaign.Retired);
            Check(WinterPressure.FinalCourse(played,played.Succession()).Offered==false);
            Check(played.Entrust(Role.Oswin).RecordTransfer().Campaign.Retired);
            if(!prior.Frozen)continue;
            var checkedIn=path.Entrust(Role.Oswin).RecordTransfer().Entrust(Role.Ilena);
            var certified=WinterPressure.FinalCourse(checkedIn,checkedIn.Succession());
            var reconsidered=checkedIn.Reconsider().LocalAct("白榆:local").CityDay(checkedIn.FinalDay)
                .ConcludeCities().LocalAct("accept");
            var revision=WinterPressure.FinalCourse(reconsidered,reconsidered.Succession());
            Check(revision.DocumentedVoluntary==certified.Voluntary && !revision.AwaitingOffer);
            Check((revision with {Balance=Example(certified.Voluntary?1:0)}).Voluntary==certified.Voluntary);
            var firstIlena=played.Reconsider().LocalAct("白榆:local").CityDay(played.FinalDay)
                .ConcludeCities().LocalAct("accept");
            var oldAccession=WinterPressure.FinalCourse(firstIlena, firstIlena.Succession());
            Check(firstIlena.Campaign.Response is { SawAccession:true,SawRetirement:false });
            Check(oldAccession.DocumentedVoluntary==certified.Voluntary && !oldAccession.AwaitingOffer);
            Check(firstIlena.Cabinet().Ruptured && reconsidered.Cabinet().Ruptured);
            var later=path.Entrust(Role.Ilena).Reconsider().LocalAct("白榆:local").CityDay(path.FinalDay)
                .ConcludeCities().LocalAct("accept").RecordAccession();
            Check(later.Campaign.Response is { SawAccession:false,SawRetirement:false });
            Check(WinterPressure.FinalCourse(later,later.Succession()).DocumentedVoluntary==null);
        }
    }
}
