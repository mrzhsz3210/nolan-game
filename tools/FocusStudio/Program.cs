using System.Diagnostics;
using System.Text.Json;
using Nolan.Core.Focus;

var root = AppContext.BaseDirectory;
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web)
{
    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
};
var seed = Directory.GetFiles(Path.Combine(root, "seed"), "*.json").Order()
    .SelectMany(p => JsonSerializer.Deserialize<JsonElement[]>(File.ReadAllText(p), json)!).ToArray();
if (args.Contains("--check"))
{
    Checks.Run(seed.Select(e => e.Deserialize<Node>(json)!).ToArray());
    return;
}
var home = Environment.GetEnvironmentVariable("NOLAN_FOCUS_HOME") ??
    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Nolan", "FocusStudio");
Directory.CreateDirectory(home);
var draft = Path.Combine(home, "draft.json");
var ticket = Path.Combine(home, "session.txt");
using var mutex = new Mutex(true, "Local\\Nolan.FocusStudio." + Path.GetFileName(home), out bool first);
bool headless = args.Contains("--headless");
void Browse(string url)
{
    if (headless) Console.WriteLine(url);
    else Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
}
if (!first)
{
    if (File.Exists(ticket) && Uri.TryCreate(File.ReadAllText(ticket), UriKind.Absolute, out var uri)
       && uri.Scheme == "http" && uri.Host == "127.0.0.1") Browse(uri.AbsoluteUri);
    return;
}
var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = root, WebRootPath = Path.Combine(root, "wwwroot") });
builder.Logging.ClearProviders();
builder.WebHost.ConfigureKestrel(o => o.Listen(System.Net.IPAddress.Loopback, 0));
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Encoder = json.Encoder);
var app = builder.Build();
var token = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(24));
string origin = "";
var sync = new object();
int version = 0;
app.Use(async (ctx, next) =>
{
    var req = ctx.Request;
    if ("http://" + req.Host.Value != origin || (req.Headers.Origin.Count > 0 && req.Headers.Origin != origin) ||
        (req.Path.StartsWithSegments("/api") && req.Headers["X-Studio"] != token))
    { ctx.Response.StatusCode = 403; return; }
    ctx.Response.Headers.CacheControl = "no-store";
    ctx.Response.Headers.ContentSecurityPolicy = "default-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
    try { await next(); }
    catch (Exception ex) when (!ctx.Response.HasStarted)
    { ctx.Response.StatusCode = 400; await ctx.Response.WriteAsJsonAsync(new { error = ex.Message }); }
});
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapGet("/api/load", () =>
{
    lock (sync)
    {
        string? raw = File.Exists(draft) ? File.ReadAllText(draft) : null;
        return Results.Json(new { seed, raw, version, home }, json);
    }
});
app.MapGet("/api/backups", () =>
{
    lock (sync)
        return Results.Json(Enumerable.Range(0, 25)
            .Select(i => new { i, path = Path.Combine(home, $"backup-{i:D2}.json") })
            .Where(item => File.Exists(item.path))
            .Select(item => new { index = item.i, time = File.GetLastWriteTime(item.path).ToString("yyyy-MM-dd HH:mm:ss") })
            .OrderByDescending(item => item.time).ToArray());
});
app.MapGet("/api/backup/{index:int}", (int index) =>
{
    if (index is < 0 or >= 25) throw new ArgumentException("无此备份");
    lock (sync) return Results.Text(File.ReadAllText(Path.Combine(home, $"backup-{index:D2}.json")), "application/json");
});
app.MapPost("/api/check", (Packet p) => Results.Json(Review.Check(p.Nodes), json));
app.MapPost("/api/pacing", (Packet p) => Results.Json(Pacing.Compare(p.Nodes, p.Tree, p.Settings ?? new()), json));
app.MapPost("/api/example", (Packet p) => Results.Json(Examples.Build(p.Nodes, p.Tree, p.Route, p.Settings), json));
app.MapPost("/api/run", (Packet p) =>
{
    var issues = Review.Check(p.Nodes);
    var error = issues.FirstOrDefault(x => x.Error);
    if (error != null) throw new ArgumentException(error.Id + " " + error.Reason);
    var run = new FocusSession(p.Nodes, p.Tree, p.Settings);
    int step = 0;
    foreach (var cmd in p.Orders ?? [])
    {
        step++;
        try { run.Apply(cmd); }
        catch (Exception e) { throw new ArgumentException($"操作 {step} · {cmd.Id} {e.Message}"); }
    }
    return Results.Json(run.Snapshot(), json);
});
app.MapPost("/api/save", (JsonElement data) =>
{
    lock (sync)
    {
        if (data.GetProperty("version").GetInt32() != version)
            return Results.Conflict(new { error = "另一窗口已保存。请先导出本页，再刷新核对。" });
        var doc = data.GetProperty("doc");
        if (doc.GetProperty("format").GetInt32() != 1 || doc.GetProperty("nodes").GetArrayLength() < 1)
            throw new ArgumentException("稿件格式无效");
        var tmp = draft + ".tmp";
        File.WriteAllText(tmp, doc.GetRawText());
        if (File.Exists(draft))
        {
            var oldest = Enumerable.Range(0, 25).Select(i => Path.Combine(home, $"backup-{i:D2}.json"))
                .OrderBy(p => File.Exists(p) ? File.GetLastWriteTimeUtc(p) : DateTime.MinValue).First();
            File.Replace(tmp, draft, oldest);
        }
        else File.Move(tmp, draft);
        return Results.Ok(new { version = ++version });
    }
});
app.MapPost("/api/quit", (HttpContext c) =>
{
    c.Response.OnCompleted(() => { app.Lifetime.StopApplication(); return Task.CompletedTask; });
    return Results.Ok(new { closed = true });
});
await app.StartAsync();
origin = app.Urls.Single();
var address = origin + "/#" + token;
File.WriteAllText(ticket, address);
Browse(address);
await app.WaitForShutdownAsync();
GC.KeepAlive(mutex);
record Packet(Node[] Nodes, string Tree = "", Order[]? Orders = null, Tuning? Settings = null, string Route = "");
