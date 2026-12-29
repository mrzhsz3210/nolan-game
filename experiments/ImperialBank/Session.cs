using System.Text.Json;

namespace ImperialBank;

internal sealed record Request(string Version, Order Order);
internal sealed record SaveFile(int Format, Order[] Log);
internal sealed class Stale : Exception;
internal sealed class Denied : Exception;

/// <summary>本机单局，四个独立入口。旧网页不能把先前试算或轮次的指令交到新状态。</summary>
internal sealed class Session
{
    private readonly string folder;
    private readonly object gate = new();
    private readonly Dictionary<string, Audience> seats = [];
    private readonly Dictionary<int, Campaign> slots = [];
    private string version = Token();
    private Campaign game = new();
    private Order[] log = [];
    internal string Master { get; } = Token();
    private static string Token() => Guid.NewGuid().ToString("N");
    private string PathFor(int index) => Path.Combine(folder, $"slot-{index}.json");

    public Session(string path)
    {
        folder = path;
        Directory.CreateDirectory(folder);
        ResetSeats();
        foreach (int slot in Enumerable.Range(0, 4))
        {
            if (!File.Exists(PathFor(slot))) continue;
            try { slots[slot] = Read(slot).State; }
            catch (Exception e) when (e is IOException or InvalidOperationException or JsonException or ArgumentException)
            {
                Console.WriteLine($"第 {slot} 份记录无法校验，已跳过。");
            }
        }
    }

    private void ResetSeats()
    {
        seats.Clear();
        seats[Master] = Audience.Sovereign;
        foreach (var role in new[] { Audience.Office, Audience.Union, Audience.Household }) seats[Token()] = role;
    }

    public Audience Seat(string token)
    {
        lock (gate)
        {
            if (!seats.TryGetValue(token, out var actor) || actor != Audience.Sovereign && game.Run == null)
                throw new Denied();
            return actor;
        }
    }

    public object Query(string key)
    {
        lock (gate)
        {
            var actor = Seat(key);
            if (actor != Audience.Sovereign) return new { version, letter = Reports.Recipient(game, actor) };
            return new
            {
                version, state = Reports.Sovereign(game),
                slots = slots.OrderBy(x => x.Key).Select(x => new
                {
                    index = x.Key, stage = x.Value.Stage.ToString(), mode = x.Value.Control.Mode,
                    warrant = x.Value.Warrant
                }).ToArray(),
                links = game.Run == null ? null : seats.Where(x => x.Value != Audience.Sovereign)
                    .ToDictionary(x => x.Value.ToString(), x => "/" + x.Key + "/")
            };
        }
    }

    public object Handle(string key, Request request, bool preview)
    {
        lock (gate)
        {
            var actor = Seat(key);
            var command = request.Order;
            if (command == null || command.Act == null || actor is Audience.Union or Audience.Household ||
                (actor == Audience.Office) != (command.Act == "reply") || preview && actor != Audience.Sovereign)
                throw new Denied();
            if (version != request.Version) throw new Stale();
            if (preview) return Reports.Preview(game, command);
            switch (command)
            {
                case { Act: "save", A: >= 1 and <= 3, B: null, C: null }:
                    Write(command.A.Value, log, game);
                    break;
                case { Act: "load", A: >= 0 and <= 3, B: null, C: null }:
                    (game, log) = Read(command.A.Value);
                    ResetSeats();
                    break;
                case { Act: "reset", A: null, B: null, C: null }:
                    game = new();
                    log = [];
                    ResetSeats();
                    break;
                default:
                    var result = game.Do(command);
                    // 复函是同一份尚未寄出的草稿。只保存最后选择，改回默认即撤销改写。
                    // 降档和日内补付均不以复函为条件，原有签发记录不受影响。
                    Order[] changed = command.Act != "reply" ? [.. log, command] :
                        command.A == 0 ? [.. log.Where(x => x.Act != "reply")] :
                        [.. log.Where(x => x.Act != "reply"), command];
                    Write(0, changed, result);
                    log = changed;
                    game = result;
                    break;
            }
            version = Token();
            return Query(key);
        }
    }

    private void Write(int index, Order[] saved, Campaign data)
    {
        var path = PathFor(index);
        var temp = path + "." + Token() + ".tmp";
        File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(new SaveFile(1, saved)));
        File.Move(temp, path, overwrite: true);
        slots[index] = data;
    }

    private (Campaign State, Order[] Commands) Read(int index)
    {
        var path = PathFor(index);
        if (!File.Exists(path) || new FileInfo(path).Length > 65536)
            throw new InvalidOperationException("记录遗失或无法识别。");
        var snapshot = JsonSerializer.Deserialize<SaveFile>(File.ReadAllBytes(path));
        if (snapshot is not { Format: 1, Log: { Length: <= 128 } } || snapshot.Log.Any(x => x == null))
            throw new InvalidOperationException("档案格式与本次试演不符。");
        return (snapshot.Log.Aggregate(new Campaign(), (g, x) => g.Do(x)), snapshot.Log);
    }
}
