using System.Diagnostics;
using System.Reflection;
using ImperialBank;

Console.OutputEncoding = System.Text.Encoding.UTF8;
if (args.Contains("--check")) { Checks.Run(); return; }

var root = AppContext.BaseDirectory;
var folder = args.Contains("--isolated") ? Path.Combine(root, "checks", Guid.NewGuid().ToString("N")) :
    Path.Combine(root, "saves");
var session = new Session(folder);
var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { Args = [], ContentRootPath = root });
builder.Logging.ClearProviders();
builder.WebHost.ConfigureKestrel(k =>
{
    k.Listen(System.Net.IPAddress.Loopback, 0);
    k.Limits.MaxRequestBodySize = 4096;
});
var app = builder.Build();
var assets = new Dictionary<string, string>();
foreach (var name in new[] { "index.html", "letter.html", "desk.js", "letter.js", "desk.css" })
{
    using var file = Assembly.GetExecutingAssembly().GetManifestResourceStream("ImperialBank.Web." + name);
    using var reader = new StreamReader(file!);
    assets[name] = reader.ReadToEnd();
}

app.Use(async (ctx, next) =>
{
    if (ctx.Request.Host.Host != "127.0.0.1" || ctx.Request.Headers.TryGetValue("Origin", out var origin) &&
        origin.ToString() != "http://" + ctx.Request.Host)
    {
        ctx.Response.StatusCode = 403;
        return;
    }
    ctx.Response.Headers.CacheControl = "no-store";
    ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["Content-Security-Policy"] =
        "default-src 'self'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
    try { await next(); }
    catch (Denied) { ctx.Response.StatusCode = 404; }
    catch (Stale) { ctx.Response.StatusCode = 409; }
    catch (Exception e) when (e is InvalidOperationException or ArgumentException or System.Text.Json.JsonException)
    { ctx.Response.StatusCode = 400; }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException)
    { ctx.Response.StatusCode = 507; }
});
var routes = app.MapGroup("/{key}");
routes.MapGet("/", (string key) => Results.Content(assets[session.Seat(key) == Audience.Sovereign ? "index.html" : "letter.html"],
    "text/html; charset=utf-8"));
routes.MapGet("/app.js", (string key) => Results.Content(assets[session.Seat(key) == Audience.Sovereign ? "desk.js" : "letter.js"],
    "text/javascript; charset=utf-8"));
routes.MapGet("/desk.css", (string key) =>
{
    session.Seat(key);
    return Results.Content(assets["desk.css"], "text/css; charset=utf-8");
});
routes.MapGet("/view", (string key) => session.Query(key));
routes.MapPost("/preview", (string key, Request payload) => session.Handle(key, payload, true));
routes.MapPost("/act", (string key, Request payload) => session.Handle(key, payload, false));
await app.StartAsync();
var url = app.Urls.Single() + "/" + session.Master + "/";
Console.WriteLine(url);
Console.WriteLine("《道阻且长》 · 帝国银行独立试演    请保留这个窗口。结束时按 Ctrl+C。");
if (!args.Contains("--headless"))
{
    try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
    catch { Console.WriteLine("请复制上方地址到本机浏览器。"); }
}
await app.WaitForShutdownAsync();
