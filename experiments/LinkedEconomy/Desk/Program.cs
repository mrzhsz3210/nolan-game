using System.Diagnostics;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Nolan.Linked;
using Nolan.Linked.Desk;

Console.OutputEncoding = new UTF8Encoding(false);
if (args.Contains("--check") || args.Contains("--sweep"))
{
    new Suite().Run(args.Contains("--sweep"));
    return;
}
if (args is ["--sample", var id])
{
    Console.WriteLine(Wire.Json(Report.Months(TwoCitySession.Run(Catalog.Find(id)))));
    return;
}
if (args is ["--export", var folder])
{
    Archive.Build(Path.GetFullPath(folder));
    return;
}
if (args.Contains("--help"))
{
    Console.WriteLine("TwoCities   --check  |  --sweep  |  --export <folder>  |  --sample regular  |  --headless");
    return;
}
if (args.Length != 0 && args is not ["--headless"]) throw new ArgumentException("运行 --help 查看参数。");

var host = WebApplication.CreateSlimBuilder(new WebApplicationOptions { Args = [], ContentRootPath = AppContext.BaseDirectory });
host.Logging.ClearProviders();
host.WebHost.ConfigureKestrel(o =>
{
    o.Listen(System.Net.IPAddress.Loopback, 0);
    o.Limits.MaxRequestBodySize = 8192;
});
var app = host.Build();
var entry = "/" + Guid.NewGuid().ToString("N") + "/";
var page = Archive.Page(null);
app.Use(async (ctx, next) =>
{
    if(ctx.Request.Host.Host != "127.0.0.1") {ctx.Response.StatusCode = 400; return;}
    var headers = ctx.Response.Headers;
    headers["Cache-Control"] = "no-store";
    headers["X-Content-Type-Options"] = "nosniff";
    headers["Referrer-Policy"] = "no-referrer";
    headers["Content-Security-Policy"] = "default-src 'self'; connect-src 'self'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; img-src 'self' data:; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";
    try { await next(); }
    catch (Exception x) when (x is ArgumentException or JsonException or BadHttpRequestException)
    {
        ctx.Response.StatusCode = 400;
        await ctx.Response.WriteAsync("参数有误，请重选方案。");
    }
});
var api = app.MapGroup(entry);
api.MapGet("/",()=>Results.Content(page, "text/html; charset=utf-8"));
api.MapPost("book", async (HttpContext ctx)=>
{
    var scenario = await ctx.Request.ReadFromJsonAsync<Experiment>(Wire.Options)
        ?? throw new ArgumentException();
    var run = TwoCitySession.Run(scenario);
    return Results.Json(Report.Months(run),Wire.Options);
});
api.MapPost("voice",async (HttpContext ctx)=>
{
    var q = await ctx.Request.ReadFromJsonAsync<VoiceRequest>(Wire.Options)
        ?? throw new ArgumentException();
    var run = TwoCitySession.Run(q.Scenario, q.Month);
    return Results.Json(Voices.Read(run,q.Month,q.Role,q.Evidence),Wire.Options);
});
await app.StartAsync();
var url = app.Urls.Single()+entry;
Console.WriteLine(url);
Console.WriteLine("白榆与铎林  ·  两城二十四个月\n本机离线演示。请保留此窗口，关闭或按 Ctrl+C 即退出。");
if (!args.Contains("--headless"))
{
    try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
    catch { Console.WriteLine("请把上面的本机地址复制到浏览器。"); }
}
await app.WaitForShutdownAsync();

internal sealed record VoiceRequest(Experiment Scenario,int Month,int Role,bool Evidence);
