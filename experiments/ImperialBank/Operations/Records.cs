using System.Text.Json;

namespace BankOperations;

internal sealed record Request(string Version, Command Command);
internal sealed record Archive(int Schema, Command[] Trail);
internal sealed record Mark(int Slot, int Month, int Mode, int Horizon, bool HasDraft, string Pending);
internal sealed class Superseded : Exception;

/// <summary>连续经营使用自己的记录格式。主存档与手存分开，浏览器只交意图和本页时点。</summary>
internal sealed class Records
{
    private const int MaxLength=32*1024*1024;
    private readonly object gate=new();
    private readonly string folder;
    private readonly Dictionary<int,Mark> marks=[];
    private Command[] path=[];
    private Run run=new();
    private string version=Guid.NewGuid().ToString("N");
    private string FileName(int i)=>Path.Combine(folder,$"account-{i}.json");

    public Records(string directory)
    {
        folder=directory;
        Directory.CreateDirectory(directory);
        for(int i=0;i<=3;i++)
        {
            if (!File.Exists(FileName(i))) continue;
            try { marks[i]=Describe(i,Restore(i).Game); }
            catch(Exception e) when (e is IOException or JsonException or InvalidOperationException or ArgumentException)
            { Console.WriteLine($"第 {i} 份记录无法校验，已保留原件。"); }
        }
    }

    private static Mark Describe(int i,Run r) => new(i,r.Month,r.Active?(int)r.Mode:-1,r.Horizon,
        !r.Draft.IsEmpty,r.Pending.ToString());

    private (Run Game,Command[] Trail) Restore(int slot)
    {
        var file=FileName(slot);
        if(!File.Exists(file)||new FileInfo(file).Length>MaxLength) throw new InvalidOperationException("档案无法读取。");
        var archived=JsonSerializer.Deserialize<Archive>(File.ReadAllBytes(file));
        if(archived is not { Schema:2, Trail:not null } || archived.Trail.Any(x=>x==null))
            throw new InvalidOperationException("档案格式不符。");
        var snapshot=archived.Trail.Aggregate(new Run(),(state,instruction)=>state.Do(instruction));
        return (snapshot,archived.Trail);
    }

    private void Store(int slot,Run snapshot,Command[] actions)
    {
        var content=JsonSerializer.SerializeToUtf8Bytes(new Archive(2,actions));
        if (content.Length>MaxLength) throw new InvalidOperationException("本机记录过大，请保留一份手存。");
        string destination=FileName(slot);
        string temp=destination+"."+Guid.NewGuid().ToString("N")+".tmp";
        File.WriteAllBytes(temp,content);
        File.Move(temp,destination,overwrite:true);
        marks[slot]=Describe(slot,snapshot);
    }

    public object View()
    {
        lock(gate) return new { version,state=Views.View(run),saves=marks.Values.OrderBy(s=>s.Slot).ToArray() };
    }

    public object ReadBook(int period,string id)
    {
        lock(gate)
        {
            if (id!=version) throw new Superseded();
            return Views.Book(run,period);
        }
    }

    public object Apply(Request request)
    {
        lock(gate)
        {
            if (version!=request.Version) throw new Superseded();
            var cmd=request.Command ?? throw new InvalidOperationException("未收到操作。");
            switch(cmd)
            {
                case {Act:"save",Value:>=1 and <=3,Changes:null}:
                    Store(cmd.Value.Value,run,path);
                    break;
                case {Act:"load",Value:>=0 and <=3,Changes:null}:
                    (run,path)=Restore(cmd.Value.Value);
                    break;
                case {Act:"reset",Value:null,Changes:null}:
                    run=new();
                    path=[];
                    break;
                default:
                    var next=run.Do(cmd);
                    // 同一个时点连续移动控件只存最后一份草案。跨月、签发和实际办理一律保留。
                    Command[] updated=path.Length>0 && path[^1].Act=="draft" && cmd.Act=="draft" ?
                        [..path[..^1],cmd] : [..path,cmd];
                    Store(0,next,updated);
                    run=next;
                    path=updated;
                    break;
            }
            version=Guid.NewGuid().ToString("N");
            return View();
        }
    }
}
