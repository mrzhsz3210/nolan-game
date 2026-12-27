using System.Text.Json;
using System.Text.Json.Serialization;
using Nolan.Core.Winter;

namespace Nolan.Persistence;

public sealed record SaveSlot(string Key, string Caption, string When, bool Valid, DateTime Created);
public sealed record Journal(string Slot, int Format, WinterSave Data);
public sealed record EndIndex(string[] Titles);

/// <summary>独立的本机试演槽。先校验新内容，再通过同目录的临时文件替换。读失败不自动开新局。</summary>
public sealed partial class WinterSaves
{
    public const int Format = 1;
    private readonly string _folder;
    private readonly WinterPack _pack;
    // 已确认不能读的文件单独保留，恢复时不可拿它顶掉上一份可读备份。
    private readonly HashSet<string> _unreadable = new(StringComparer.OrdinalIgnoreCase);
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };
    public WinterSaves(string folder, WinterPack pack)
    {
        _folder = Path.GetFullPath(folder);
        _pack = pack;
    }

    public static string NewKey() => Guid.NewGuid().ToString("N")[..12];

    private string Resolve(string key)
    {
        if (key.Length is 0 or > 96 || key.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_'))
            throw new ArgumentException("无效存档标识。");
        return Path.Combine(_folder, key+".json");
    }
    private void Atomic(string key, byte[] data, bool createOnly = false)
    {
        var file = Resolve(key);
        Directory.CreateDirectory(_folder);
        var temp = file+"."+NewKey()+".tmp";
        using (var stream = new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
        {
            stream.Write(data);
            stream.Flush(true);
        }
        if (!createOnly && File.Exists(file))
        {
            string old=_unreadable.Contains(key) ? file+"."+NewKey()+".damaged" : file+".bak";
            File.Replace(temp,file,old);
        }
        else File.Move(temp,file);
        _unreadable.Remove(key);
    }
    public void Save(string key, WinterSave state)
    {
        if(key.Equals("seen",StringComparison.OrdinalIgnoreCase) || key.StartsWith("dossier-",StringComparison.OrdinalIgnoreCase)
            || key.StartsWith("exercise-",StringComparison.OrdinalIgnoreCase)
            || key.StartsWith("paper-",StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("此键保留给全局档案。");
        WinterSession.Restore(_pack,state);
        Atomic(key, JsonSerializer.SerializeToUtf8Bytes(new Journal(key,Format,state),Json));
    }
    public void Milestone(WinterSave state)
    {
        if (state.Active != null || state.Finished.Length == 0) throw new InvalidOperationException("尚未完篇。");
        Save("history-"+state.Id+"-"+NewKey(),state);
        var list = Seen().Concat(state.Finished.Select(x => x.FinalTitle)).Distinct().Order().ToArray();
        Atomic("seen",JsonSerializer.SerializeToUtf8Bytes(new EndIndex(list),Json));
    }
    public string[] Seen()
    {
        var file = Resolve("seen");
        if (!File.Exists(file)) return [];
        try
        {
            if(new FileInfo(file).Length>1_000_000)throw new InvalidDataException("试演目录过大。");
            var titles=JsonSerializer.Deserialize<EndIndex>(File.ReadAllBytes(file),Json)?.Titles;
            if(titles==null || titles.Any(t=>string.IsNullOrWhiteSpace(t) || t.Length>128))
                throw new InvalidDataException("试演目录不可读。");
            return titles;
        }
        catch(Exception e) when(e is JsonException or InvalidDataException)
        {
            // 目录只作索引。它损坏时，从仍能校验通过的篇章恢复收藏，不从临时档授予成就。
            _unreadable.Add("seen");
            var restored=new HashSet<string>();
            foreach(var entry in List("history-").Where(x=>x.Valid))
            {
                var state=Load(entry.Key).Capture();
                if(state.Active==null)foreach(var part in state.Finished)restored.Add(part.FinalTitle);
            }
            return restored.Order().ToArray();
        }
    }
    public void Month(WinterSave state)
    {
        var ch = state.Active ?? throw new InvalidOperationException("没有活动篇章。");
        if (ch.Minute % WinterTime.Day != 0 || WinterTime.Date(ch.Minute).Day != 1 ||
            ch.DeliveredReports >= ch.Reports.Length) throw new InvalidDataException("不是月初未送达的报告。");
        Save($"month-{state.Id}-{(int)ch.Role}-{WinterTime.Date(ch.Minute):yyyyMM}",state);
    }
    /// <summary>切换历史时暂存续玩档。坏文件和可读备份分别保留，其他位置仍能载入。</summary>
    public bool PreserveResume()
    {
        if(!Has("resume"))return true;
        WinterSave state;
        bool valid=true;
        try { state=Load("resume").Capture(); }
        catch(InvalidDataException)
        {
            valid=false;
            if(!Has("resume",true))return false;
            try { state=Load("resume",backup:true).Capture(); }
            catch(InvalidDataException){ return false; }
        }
        if(state.Active!=null || !valid)Save("held-"+NewKey(),state);
        return valid;
    }
    public WinterSession Load(string key, ulong? seed = null, bool backup = false)
    {
        try
        {
            var result=ReadJournal(key,seed,backup);
            if(!backup)_unreadable.Remove(key);
            return result;
        }
        catch(InvalidDataException)
        {
            if(!backup)_unreadable.Add(key);
            throw;
        }
    }
    private WinterSession ReadJournal(string key, ulong? seed, bool backup)
    {
        var file = Resolve(key)+(backup ? ".bak" : "");
        if (new FileInfo(file).Length > 4_000_000) throw new InvalidDataException("文件大小超出试演存档范围。");
        try
        {
            var save = JsonSerializer.Deserialize<Journal>(File.ReadAllBytes(file), Json);
            if (save is null || save.Format != Format || save.Slot != key || save.Data == null)
                throw new InvalidDataException("存档类型或版本不符。");
            return WinterSession.Restore(_pack, save.Data, seed);
        }
        catch(Exception ex) when(ex is JsonException or ArgumentException or NullReferenceException or KeyNotFoundException
            or InvalidOperationException or IndexOutOfRangeException or OverflowException)
        {
            throw new InvalidDataException("存档内容与试演剧本不一致。",ex);
        }
    }
    public bool Has(string key, bool backup = false) => File.Exists(Resolve(key)+(backup ? ".bak" : ""));
    public IEnumerable<SaveSlot> List(string prefix, int limit = int.MaxValue)
    {
        if (!Directory.Exists(_folder)) yield break;
        foreach(var file in new DirectoryInfo(_folder).EnumerateFiles("*.json")
            .Where(x=>x.Name.StartsWith(prefix,StringComparison.Ordinal) && x.Name!="seen.json")
            .OrderByDescending(x=>x.LastWriteTimeUtc).ThenBy(x=>x.Name).Take(limit))
        {
            var key = Path.GetFileNameWithoutExtension(file.Name);
            if(key.Length is 0 or >96 || key.Any(c=>!char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_'))
                continue;
            string caption, when;
            bool valid;
            try
            {
                var state = Load(key).Capture();
                var who = state.Active ?? state.Finished.LastOrDefault();
                caption = state.Name + "   /   " + (who == null ? "国界" : _pack.Person(who.Role).Name);
                when = state.Active == null ? $"{state.Finished.Length} 段已归档    {state.Notes}" :
                    WinterTime.Stamp(who!.Minute) + (who.Pending != null ? "    待答" : "");
                valid = true;
            }
            catch(Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException or ArgumentException)
            {
                caption="无法读取这份存档"; when=key; valid=false;
            }
            yield return new(key,caption,when,valid,file.LastWriteTime);
        }
    }
}
