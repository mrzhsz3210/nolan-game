using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using Elm;

Console.OutputEncoding=System.Text.Encoding.UTF8;
if (args.Contains("--check")) { Checks.Run(); return; }
if (args.Contains("--years"))
{
    Console.WriteLine("home,preset,income,spent,shortage,owed,saved,wishMonth");
    foreach (int h in Enumerable.Range(0,4))
        foreach (int p in Enumerable.Range(0,4))
        {
            var a=Year.Run(h,Year.Preset(p)).Months;
            Console.WriteLine(FormattableString.Invariant(
                $"{Year.Homes[h].Name},{p},{a.Sum(x=>x.Bill.Income):F2},{a.Sum(x=>x.Bill.Sales):F2},{a.Sum(x=>x.Bill.Short):F2},{a.Last().Bill.End.Owed:F2},{a.Last().Bill.End.Savings:F2},{a.Last().WishMonth}"));
        }
    return;
}
if (args.Contains("--sample"))
{
    Console.WriteLine(JsonSerializer.Serialize(Enumerable.Range(0,4).Select(Bridge.Read),
        new JsonSerializerOptions(JsonSerializerDefaults.Web){ WriteIndented=true }));
    return;
}
var host=WebApplication.CreateSlimBuilder(new WebApplicationOptions
{
    Args=[], ContentRootPath=AppContext.BaseDirectory
});
host.Logging.ClearProviders();
host.WebHost.ConfigureKestrel(o=>{
    o.Listen(System.Net.IPAddress.Loopback,0);
    o.Limits.MaxRequestBodySize=32768;
});
var app=host.Build();
var entry="/"+Guid.NewGuid().ToString("N")+"/";
using var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("WhiteElm.Desk.html")!);
var page=reader.ReadToEnd();
app.Use(async (ctx,next)=>{
    if (ctx.Request.Host.Host!="127.0.0.1") { ctx.Response.StatusCode=400; return; }
    ctx.Response.Headers.CacheControl="no-store";
    ctx.Response.Headers["Content-Security-Policy"]="default-src 'self'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; frame-ancestors 'none'; base-uri 'none'";
    try { await next(); }
    catch (ArgumentException) { ctx.Response.StatusCode=400; }
});
var api=app.MapGroup(entry);
api.MapGet("/",()=> Results.Content(page,"text/html; charset=utf-8"));
api.MapGet("setup",()=>new { Year.Homes, Presets=Enumerable.Range(0,4).Select(Year.Preset) });
api.MapPost("year/{home:int}",(int home,Choice[] plan)=>Year.Run(home,plan));
api.MapGet("hundred",(bool even,int aid,bool tab,bool scarcity,int technique,bool collect)=>
    Hundred.Run(even,aid,tab,scarcity,technique,collect));
api.MapGet("bridge/{mode:int}",(int mode)=>Bridge.Read(mode));
api.MapPost("winter",(string[] actions)=>Winter.Replay(actions).View());
await app.StartAsync();
var url=app.Urls.Single()+entry;
Console.WriteLine(url);
Console.WriteLine("白榆市民的一年 · 离线试算 | 此窗口需保持开启。结束时关闭本窗口或按 Ctrl+C。");
if (!args.Contains("--headless"))
{
    try { Process.Start(new ProcessStartInfo(url){UseShellExecute=true}); }
    catch { Console.WriteLine("请复制上方地址到浏览器。"); }
}
await app.WaitForShutdownAsync();
