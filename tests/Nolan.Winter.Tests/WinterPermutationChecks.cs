using System.Collections.Immutable;
using Nolan.Core.Winter;
using static Nolan.Core.Winter.Role;

internal static class WinterPermutationChecks
{
    // 额外混排只用于开发。输入包含相互排斥的答复，不能把前提消失的选择强行塞进账本。
    public static void Run(WinterPack pack,int length)
    {
        var articles=pack.Book.Scenes.Where(s=>s.Role!=Mathilde && s.Choices.Length>1).ToArray();
        var seen=new HashSet<string>();
        var endings=new HashSet<string>();
        int small=1000,large=0,unused=0;
        var generator=new Random(912012);
        var clock=System.Diagnostics.Stopwatch.StartNew();
        for(int i=0;i<length;i++)
        {
            double fraction=(i%4) switch {0=>.17,1=>.42,2=>.75,_=>1};
            var answers=articles.Where(x=>generator.NextDouble()<fraction)
                .ToImmutableDictionary(e=>e.Id,e=>e.Choices[generator.Next(e.Choices.Length)].Id);
            try
            {
                var order=new WinterScript("混排"+(i+1),answers,(i&4)!=0,(i&8)!=0);
                var pass=WinterSession.Rehearse(pack,order);
                var rows=pass.Sheet.Days;
                int previous=800;
                foreach(var day in rows)
                {
                    if(day.Today<0 || day.Delivered!=previous+day.Today || day.Extra!=day.Delivered-800 ||
                        day.Delivered>1000 || day.Distributed!=day.Extra*10 || day.Remainder<0 || day.AtCity>day.Grant ||
                        day.Today>0 && (!day.Cargo || !day.Verified || day.Delivered>day.Listed))
                        throw new InvalidOperationException(day.ToString());
                    previous=day.Delivered;
                }
                foreach(var step in pass.Record)
                {
                    if(!step.Selected.Allowed || step.Scene.Body.Contains('{') ||
                       step.Scene.Choices.Any(c=>c.Label.Contains('{') || c.Detail.Contains('{')) ||
                       answers.TryGetValue(step.Scene.Id,out var choice) && (step.Selected.Id==choice)==pass.Unused.Contains(step.Scene.Id))
                        throw new InvalidOperationException(step.Scene.Id+" 题意、可用性或答复不符");
                    seen.Add(step.Scene.Id+"/"+step.Selected.Id);
                }
                if(answers.Count!=pass.Unused.Length+pass.Record.Count(s=>answers.GetValueOrDefault(s.Scene.Id)==s.Selected.Id))
                    throw new InvalidOperationException("指定的答复没有全部说明。");
                if(rows.Length!=32 || pass.Sheet.Street.Text.Contains('{'))throw new InvalidOperationException("账簿或短篇缺页。");
                small=Math.Min(small,previous);large=Math.Max(large,previous);
                endings.Add(pass.Sheet.EndingId);unused+=pass.Unused.Length;
                if((i+1)%64==0)Console.WriteLine($"PASS {i+1} / {length}  mixed receipts  {clock.Elapsed.TotalSeconds:F1}s");
            }
            catch(Exception e)
            {
                throw new InvalidOperationException($"第 {i+1} 份混排 {string.Join(' ',answers.Select(p=>p.Key+'='+p.Value))}",e);
            }
        }
        Console.WriteLine($"OK {length} replays. {small}–{large} households, {endings.Count} epilogues, {seen.Count} replies, {unused} skipped overrides.");
    }
}
