using System.Diagnostics;
using System.Reflection;
using BankOperations;

Console.OutputEncoding = System.Text.Encoding.UTF8;
if (args.Contains("--compare")) { Study.Compare(); return; }
if (args.Contains("--check")) { Verification.Check(); return; }

var root = AppContext.BaseDirectory;
var directory=args.Contains("--isolated") ? Path.Combine(root,"checks",Guid.NewGuid().ToString("N")) :
    Path.Combine(root,"saves-v2");
var bank=new Records(directory);
var builder=WebApplication.CreateSlimBuilder(new WebApplicationOptions { Args=[],ContentRootPath=root });
builder.Logging.ClearProviders();
builder.WebHost.ConfigureKestrel(option=>{
    option.Listen(System.Net.IPAddress.Loopback,0);
    option.Limits.MaxRequestBodySize=4096;
});
var app=builder.Build();
var entry="/"+Guid.NewGuid().ToString("N")+"/";
app.Use(async (ctx,next)=>{
    if(ctx.Request.Host.Host!="127.0.0.1" || ctx.Request.Headers.TryGetValue("Origin",out var origin) &&
       origin.ToString()!="http://"+ctx.Request.Host)
    {
        ctx.Response.StatusCode=403;
        return;
    }
    ctx.Response.Headers.CacheControl="no-store";
    ctx.Response.Headers["Referrer-Policy"]="no-referrer";
    ctx.Response.Headers["Content-Security-Policy"]="default-src 'self'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
    ctx.Response.Headers["X-Content-Type-Options"]="nosniff";
    try { await next(); }
    catch(Superseded) { ctx.Response.StatusCode=409; }
    catch(InvalidOperationException e) { ctx.Response.StatusCode=400; await ctx.Response.WriteAsync(e.Message); }
    catch(Exception e) when (e is ArgumentException or System.Text.Json.JsonException) { ctx.Response.StatusCode=400; }
    catch(Exception e) when(e is IOException or UnauthorizedAccessException) { ctx.Response.StatusCode=507; }
});
var api=app.MapGroup(entry);
foreach(var (file,mime) in new[]{("index.html","text/html"),("operations.js","text/javascript"),("ledger.css","text/css")})
{
    using var source=Assembly.GetExecutingAssembly().GetManifestResourceStream("BankOperations.Web."+file);
    using var reader=new StreamReader(source!);
    string text=reader.ReadToEnd();
    api.MapGet(file=="index.html"?"/":file,()=>Results.Content(text,mime+"; charset=utf-8"));
}
api.MapGet("view",()=>bank.View());
api.MapGet("book/{period:int}",(int period,string version)=>bank.ReadBook(period,version));
api.MapPost("act",(Request payload)=>bank.Apply(payload));
await app.StartAsync();
var url=app.Urls.Single()+entry;
Console.WriteLine(url);
Console.WriteLine("《道阻且长》 · 帝国银行    连续经营试演  |  请保留本窗口，按 Ctrl+C 结束。");
if(!args.Contains("--headless"))
{
    try { Process.Start(new ProcessStartInfo(url){UseShellExecute=true}); }
    catch { Console.WriteLine("请在本机浏览器打开上方地址。"); }
}
await app.WaitForShutdownAsync();
