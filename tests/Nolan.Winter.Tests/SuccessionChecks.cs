using Nolan.Core.Winter;
using static Nolan.Core.Winter.WinterTransfer;

internal static class SuccessionChecks
{
    public static void Check()
    {
        static void Assert(bool ok,object context)
        {
            if(!ok)throw new InvalidOperationException("交接不符 "+context);
        }
        var sheet=Sample();
        Assert(sheet.Signed==Time(20,30)&&sheet.Sealed==sheet.Signed,sheet);
        var early=Read(Original,Time(20,50));
        Assert(!early.HandedOver && early.Deed.Binding==Time(20,50) && early.TrustCaptions.Length==0,early);
        foreach(var bad in new[]{
            sheet with{Signed=null},sheet with{Sealed=null},sheet with{Checked=null},sheet with{Registered=null},
            sheet with{Personal=false},sheet with{OrderVerified=false},sheet with{Registered=sheet.Sealed}
        })
        {
            var state=Read(Original,Time(23),bad);
            bool unlocked=bad.Signed==null || !bad.Personal;
            Assert(state.OswinActs==unlocked && state.IlenaActs==unlocked && !state.HandedOver &&
                !state.PersonalRetirement && state.Pressure>0 && !state.PressureEnded,state);
        }
        foreach(var prior in Enum.GetValues<PreviousPower>())
        foreach(var by in Enum.GetValues<SignaturePath>())
        foreach(bool power in new[]{false,true})
        foreach(bool late in new[]{false,true})
        {
            var input=new Transition(prior,by,power,late);
            long at=late?Time(21,10):Time(21);
            if(!power)
            {
                try { Read(input,at); throw new InvalidOperationException("误开放无实权继位"); }
                catch (ArgumentException) { }
                continue;
            }
            foreach(long now in new[]{Time(20,29),Time(20,30),Time(20,31),at-1,at,at+90})
            {
                var v=Read(input,now);
                bool done=now>=at;
                bool lost=prior is PreviousPower.Withdrawn or PreviousPower.Dismissed;
                bool keeps=prior is PreviousPower.Interim or PreviousPower.Retain;
                bool locked=now>=Time(20,30);
                Assert(v.HandedOver==done && v.OswinActs==!locked && v.IlenaActs==!locked &&
                    v.LockedAfterSignature==locked && v.LostEarlier==lost,v);
                Assert(v.PressureEnded==done && (v.Pressure==0)==done && (v.PressureFloor==0)==done,v);
                Assert(v.PersonalRetirement==(done && by!=SignaturePath.Delegated),v);
                var emperor=HistoryRules.AtTransfer("一",Role.Oswin,v,true);
                var princess=HistoryRules.AtTransfer("一",Role.Ilena,v,true);
                var absent=HistoryRules.AtTransfer("一",Role.Ilena,v,false);
                Assert(emperor.Complete==done && emperor.Main==(done && by!=SignaturePath.Delegated),emperor);
                Assert(!absent.Complete && !absent.Main,absent);
                Assert(princess.Complete==(done || lost) && princess.Main==(done && !lost && !v.InNameOnly),princess);
                if(!done)continue;
                // 两人共用同一场交接，前三份平民经历按相容试件提供。
                var others=Enum.GetValues<Role>().Skip(2).Select(r=>new Attainment(r,"一",true,true,true,true)).ToArray();
                var five=others.Append(emperor).Append(princess).ToArray();
                var result=HistoryRules.Assess("一",five);
                Assert(result.Common && result.TrueEnding==(by!=SignaturePath.Delegated && !lost && !v.InNameOnly),result);
                Assert(!HistoryRules.Assess("一",others.Append(emperor).Append(absent)).Common,absent);
                Assert(!HistoryRules.Assess("一",others.Append(emperor).Append(princess with{World="二"})).TrueEnding,princess);
                Assert(!HistoryRules.Assess("一",others.Append(HistoryRules.AtTransfer("一",Role.Oswin,v,false)).Append(princess)).TrueEnding,v);
                Assert(v.Deed.Effective==at && v.KeepsPost==keeps && !v.InNameOnly,v);
                Assert(v.RetainsEligibility==!lost && !v.Acting,v);
                Assert(v.TrustCaptions.Length==2 && v.TrustCaptions.All(t=>t.EndsWith("忠诚") && !t.Contains("奥斯温")),v);
            }
        }
    }
}
