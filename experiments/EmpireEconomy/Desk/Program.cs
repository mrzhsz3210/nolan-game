using System.Diagnostics;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.ResponseCompression;
using Nolan.EmpireEconomy;
using Nolan.EmpireEconomy.Desk;

Console.OutputEncoding = new UTF8Encoding(false);
if (args is ["--check"]) { Checks.Run(); return; }
if (args is ["--help"]) { Console.WriteLine("NationalDesk [--headless | --check | --help]"); return; }
if (args.Length != 0 && args is not ["--headless"])
    throw new ArgumentException("运行 --help 查看用法。");

var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { Args=[], ContentRootPath=AppContext.BaseDirectory });
builder.Logging.ClearProviders();
builder.WebHost.ConfigureKestrel(o =>
{
    o.Listen(IPAddress.Loopback, 0);
    o.Limits.MaxRequestBodySize = 4096;
});
builder.Services.AddResponseCompression(o =>
{
    o.Providers.Add<GzipCompressionProvider>();
    o.MimeTypes = ["application/x-ndjson","text/css","text/javascript"];
});
var app = builder.Build();
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web)
{
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    NumberHandling = JsonNumberHandling.Strict
};
var entry = "/" + Guid.NewGuid().ToString("N") + "/";
var api = app.MapGroup(entry);
var summaries = new Shelf<Extract[]>(32);
var letters = new Shelf<string>(128);
var readerStyle = Resource("Letter.css");
using var slots = new SemaphoreSlim(2);
app.UseResponseCompression();
app.Use(async (ctx,next) =>
{
    var req = ctx.Request;
    if (req.Host.Host!="127.0.0.1" || req.Host.Port!=ctx.Connection.LocalPort ||
        (req.Headers.Origin.Count > 0 && req.Headers.Origin.ToString() != "http://" + req.Host))
    {
        ctx.Response.StatusCode=403;
        return;
    }
    var headers = ctx.Response.Headers;
    headers["Cache-Control"]="no-store";
    headers["X-Content-Type-Options"]="nosniff";
    headers["Referrer-Policy"]="no-referrer";
    headers["Content-Security-Policy"]=req.Path.StartsWithSegments("/read")
        ? "default-src 'none'; style-src 'unsafe-inline'; base-uri 'none'; form-action 'none'; frame-ancestors 'self'"
        : "default-src 'self'; style-src 'self' 'unsafe-inline'; img-src data: 'self'; object-src 'none'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";
    try { await next(); }
    catch (OperationCanceledException) when (ctx.RequestAborted.IsCancellationRequested) { }
    catch (Exception ex) when (!ctx.Response.HasStarted)
    {
        bool invalid = ex is ArgumentException or BadHttpRequestException or JsonException;
        if (!invalid) Console.Error.WriteLine(ex);
        ctx.Response.StatusCode = invalid ? 400 : 500;
        await ctx.Response.WriteAsync(invalid ? "参数超出范围，请检查月份与政策。" : "本机推演未完成，请核对控制台。");
    }
});
foreach (var (path,file,type) in new[]{("/","Page.html","text/html"),("Desk.js","Desk.js","text/javascript"),
    ("Charts.js","Charts.js","text/javascript"),("Paper.css","Paper.css","text/css")})
{
    var asset=Resource(file);
    api.MapGet(path,()=>Results.Text(asset,type,Encoding.UTF8));
}
var opening=NationalEngine.Opening(Presets.All["base"]);
api.MapGet("catalog",()=>Results.Json(new
{
    cities=opening.Cities.Select(t=>t.Name),
    processes=opening.Cities.SelectMany(c=>c.Firms.Select(f=>
    {
        var role=ArcanaModule.Read(opening,f);
        return new{role.Use,role.Element};
    })),
    trades=Leaf.Names, presets=Presets.All, firstTrade=Leaf.FirstTrade, firstCell=Leaf.FirstCell,
    months=Leaf.Months
}, json));

// 每次提交独立从期初跑。只流式发已结的月表，最后一行才确认整卷完成。
api.MapPost("run",async (HttpContext ctx) =>
{
    var ct=ctx.RequestAborted;
    var p=await Input<Policy>(ctx);
    Presets.Validate(p);
    await slots.WaitAsync(ct);
    try
    {
        var engine=new NationalEngine(p);
        var extracts=new List<Extract>();
        ctx.Response.ContentType="application/x-ndjson; charset=utf-8";
        for(int month=1;month<=Leaf.Months;month++)
        {
            ct.ThrowIfCancellationRequested();
            var b=engine.Advance(month);
            if(month<=118) extracts.Add(Extract.From(b));
            await JsonSerializer.SerializeAsync(ctx.Response.Body,Leaf.Close(b),json,ct);
            await ctx.Response.Body.WriteAsync("\n"u8.ToArray(),ct);
            if(month%6==0) await ctx.Response.Body.FlushAsync(ct);
        }
        var id=summaries.Add(extracts.ToArray());
        await ctx.Response.WriteAsync(JsonSerializer.Serialize(new{id,policy=p},json)+"\n",ct);
    }
    catch (Exception ex) when (ctx.Response.HasStarted && !ct.IsCancellationRequested)
    {
        Console.Error.WriteLine(ex);
        await ctx.Response.WriteAsync("{\"error\":\"结算中断，未替换原有对照。请检查控制台。\"}\n",ct);
    }
    finally { slots.Release(); }
});
api.MapPost("letter",async (HttpContext ctx) =>
{
    var r=await Input<ReadRequest>(ctx);
    if (r.Id==null || !summaries.TryGet(r.Id,out var history))
        return Results.Text("这次阅读已过期。请重新推演。",statusCode:410);
    var letter=Letter.Read(history!,r.Month,r.Person);
    return Results.Json(new {path="/read/"+letters.Add(letter.Page(readerStyle))});
});
app.MapGet("/read/{key}",(string key)=>letters.TryGet(key,out var page)
    ? Results.Text(page,"text/html",Encoding.UTF8)
    : Results.Text("这份临时阅件已经过期。",statusCode:410));

await app.StartAsync();
string url=app.Urls.Single()+entry;
Console.WriteLine(url);
Console.WriteLine("诺岚帝国统计年鉴　·　二十城经济推演\n仅供本机查阅。保留本窗口，按 Ctrl+C 退出。");
if (args.Length==0)
{
    try { Process.Start(new ProcessStartInfo(url) {UseShellExecute=true}); }
    catch { Console.WriteLine("请将上面的本机地址复制到浏览器。"); }
}
await app.WaitForShutdownAsync();

static string Resource(string file)
{
    using var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(file)
        ?? throw new InvalidOperationException($"缺少资源 {file}"));
    return reader.ReadToEnd();
}

async Task<T> Input<T>(HttpContext ctx) where T:class
{
    if (!ctx.Request.HasJsonContentType()) throw new ArgumentException();
    return await ctx.Request.ReadFromJsonAsync<T>(json,ctx.RequestAborted) ?? throw new ArgumentException();
}

internal sealed record ReadRequest(string Id,int Month,int Person);
internal sealed class Shelf<T>(int capacity) where T:class
{
    private readonly Queue<string> order=new();
    private readonly Dictionary<string,T> pages=new();
    public string Add(T value)
    {
        lock (pages)
        {
            if (order.Count>=capacity) pages.Remove(order.Dequeue());
            var key=Guid.NewGuid().ToString("N");
            order.Enqueue(key);
            pages.Add(key,value);
            return key;
        }
    }
    public bool TryGet(string key,out T? value)
    {
        lock (pages) return pages.TryGetValue(key,out value);
    }
}
