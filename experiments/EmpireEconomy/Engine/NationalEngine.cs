using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Nolan.EmpireEconomy;

public sealed partial class NationalEngine
{
    static readonly string[] Names = ["IndustryModule","HomesModule","ArcanaModule","FiscalModule","BankModule"];
    static readonly (Phase Phase,int Role)[] Sequence =
    [
        (Phase.FiscalOpen,3), (Phase.HomeOpen,1), (Phase.IndustryPlan,0), (Phase.BankOpen,4),
        (Phase.ArcanaPlan,2), (Phase.Produce,0), (Phase.ArcanaClose,2), (Phase.FiscalClose,3),
        (Phase.HomeClose,1), (Phase.IndustryClose,0), (Phase.BankClose,4), (Phase.Migrate,1)
    ];
    static readonly Type?[] Types = Names.Select(name => typeof(NationalEngine).Assembly
        .GetType("Nolan.EmpireEconomy."+name,false)).ToArray();
    public static string[] MissingModules => Names.Where((_,i)=>Types[i]==null).ToArray();

    internal static IModule[] Modules()
    {
        if(MissingModules.Length>0)
            throw new InvalidOperationException("本库尚未编入全部分组。缺少 "+string.Join("、",MissingModules));
        return Types.Select(type=>(IModule)(Activator.CreateInstance(type!) ??
            throw new InvalidOperationException("模块应有公开无参构造。"))).ToArray();
    }

    readonly object sync=new();
    Book current;
    public NationalEngine(Policy policy)
    {
        current=Opening(policy);
        foreach(var m in Modules()) m.Step(current,Phase.Init);
        Audit.Shape(current,Foundation.Value);
        if(!Foundation.Value.Cash.All(pair=>current.Balance(pair.Key)==pair.Value) ||
            current.Payments.Count!=0 || current.Shipments.Count!=0)
            throw new InvalidOperationException("各组建账不可覆盖现金或提前处理支付。");
    }
    private NationalEngine(Book closed) { current=closed; }
    public int ClosedThrough { get { lock(sync) return current.Month; } }
    public Book Snapshot() { lock(sync) return Duplicate(current,false); }
    public Book Advance(int month)
    {
        lock(sync)
        {
            if(month!=current.Month+1 || month>Horizon)
                throw new InvalidOperationException($"月份 {month} 已关账、跳期或超出研究期限。当前已结 {current.Month} 月。");
            var next=StartMonth(current,current.Policy,month);
            var modules=Modules();
            foreach(var (phase,role) in Sequence)
            {
                next.Stage=phase;
                if(phase==Phase.IndustryClose) ExternalOrders(next);
                try
                {
                    modules[role].Step(next,phase);
                    if(phase==Phase.Produce && next.Active && next.Policy.Strike>0)
                        MeasureStoppedWork(current,next);
                    if(phase==Phase.BankClose) SettleBankOperations(current,next);
                }
                catch(Exception ex) when (ex is not OutOfMemoryException)
                {
                    throw new InvalidOperationException($"第 {month} 月 {phase} 未通过，保留上期账。"+ex.Message,ex);
                }
            }
            Audit.Check(current,next);
            // 每次先隔离结果再更换已结账。分组调用者和用户不能靠一份旧快照回写后续流水。
            var result=Duplicate(next,false);
            next.Market=NoMarket;
            current=next;
            return result;
        }
    }
    private static Book StartMonth(Book prior, Policy policy, int month)
    {
        var next=Duplicate(prior,true);
        next.Policy=policy;
        next.Month=month;
        for(int k=0;k<16;k++) next.Extra.Remove($"Engine.import.{k}");
        next.Extra.Remove($"Engine.strikeDays.{policy.Target}");
        AttachMarket(next);
        return next;
    }

    // 停工遇上缺料，单看计划和人手上限，既可能多发也可能漏发。以同一月初账为准，
    // 只撤掉本月停工，重做至实际生产。上月以前的后果保留。副本所有收付、货物和通知都丢弃。
    private static void MeasureStoppedWork(Book prior, Book actual)
    {
        int city=actual.Policy.Target;
        var firm=actual.Cities[city].Firms[6];
        if(firm.Stop<=0 || firm.Jobs==0) return;
        var trial=StartMonth(prior,actual.Policy with { Strike=0 },actual.Month);
        var modules=Modules();
        foreach(var (phase,role) in Sequence)
        {
            trial.Stage=phase;
            modules[role].Step(trial,phase);
            if(phase==Phase.Produce) break;
        }
        decimal lost=trial.Cities[city].Firms[6].JobDays-firm.JobDays;
        actual.Set($"Engine.strikeDays.{city}",Math.Clamp(lost,0,24m*firm.Jobs*firm.Stop));
    }

    static Purchase NoMarket(string _,int city,int k,decimal amount,string category)
        => throw new InvalidOperationException("已关账。");

    public IEnumerable<Book> Through(int through)
    {
        if(through<ClosedThrough || through>Horizon) throw new ArgumentOutOfRangeException(nameof(through));
        for(int month=ClosedThrough+1;month<=through;month++) yield return Advance(month);
    }

    // 保存单次月末、原方案、银行和分组账本等所有滚动信息。摘要只用于发现意外损坏。
    // 读取后不调用 Init、不开新贷款、不重发物品、不再运行前半段。
    const string Format="Nolan.EmpireEconomy.1";
    sealed record Envelope(string Format,string Checksum,JsonElement Data);
    static readonly JsonSerializerOptions Storage=new(JsonSerializerDefaults.General)
    {
        IncludeFields=true,IgnoreReadOnlyProperties=true,
        UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow,MaxDepth=40
    };
    public string Save()
    {
        lock(sync)
        {
            var snapshot=Duplicate(current,false);
            snapshot.Cash=new(snapshot.Cash.OrderBy(x=>x.Key,StringComparer.Ordinal),StringComparer.Ordinal);
            snapshot.Extra=new(snapshot.Extra.OrderBy(x=>x.Key,StringComparer.Ordinal),StringComparer.Ordinal);
            var payload=JsonSerializer.SerializeToElement(snapshot,Storage);
            return JsonSerializer.Serialize(new Envelope(Format,Sum(payload),payload),Storage);
        }
    }
    static string Sum(JsonElement data) => Convert.ToHexString(SHA256.HashData(
        JsonSerializer.SerializeToUtf8Bytes(data,Storage)));
    public static NationalEngine Resume(string checkpoint)
    {
        if(string.IsNullOrWhiteSpace(checkpoint) || checkpoint.Length>64*1024*1024)
            throw new ArgumentException("检查点为空或过长。");
        try
        {
            var file=JsonSerializer.Deserialize<Envelope>(checkpoint,Storage);
            if(file==null || file.Format!=Format || file.Data.ValueKind!=JsonValueKind.Object ||
                Sum(file.Data)!=file.Checksum) throw new InvalidDataException("检查点版本或内容校验失败。");
            var closed=file.Data.Deserialize<Book>(Storage) ?? throw new InvalidDataException("缺少月末账。");
            Audit.Shape(closed,Foundation.Value);
            _=Modules();
            return new NationalEngine(closed);
        }
        catch(JsonException ex) {throw new InvalidDataException("读取检查点失败。",ex);}
    }
}
