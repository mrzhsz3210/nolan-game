using Nolan.Core.Winter;
using System.Text.Json;

namespace Nolan.Persistence;

// 与冬赈手动档分开。按世界分册，手存只保存当前演练，不把整架原卷回退到存档时。
public sealed partial class WinterSaves
{
    private string CaseFile(string world,bool mark)
    {
        if(string.IsNullOrWhiteSpace(world) || world.Length>56)throw new InvalidDataException("听证世界名不符。");
        string key=(mark?"paper-mark-":"paper-case-")+world;
        _=Resolve(key);
        return key;
    }
    private T ReadCase<T>(string key,bool backup) where T : class
    {
        var path=Resolve(key)+(backup?".bak":"");
        if(new FileInfo(path).Length>12_000_000)throw new InvalidDataException("听证档案超出试演容量。");
        return JsonSerializer.Deserialize<T>(File.ReadAllBytes(path),Json)??throw new InvalidDataException("听证卷为空。");
    }
    private static bool InvalidPaper(Exception e)=>e is InvalidDataException or JsonException or ArgumentException or
        InvalidOperationException or KeyNotFoundException or IndexOutOfRangeException or OverflowException or NullReferenceException;
    public HearingArchive Proceedings(string world,bool backup=false)
    {
        string key=CaseFile(world,false);
        if(!Has(key) && !backup)return HearingArchive.Empty(_pack.Book.Edition,world);
        try
        {
            var result=ReadCase<HearingArchive>(key,backup);
            result.Validate(_pack.Book.Edition,world);
            return result;
        }
        catch(Exception e) when(InvalidPaper(e))
        {
            if(!backup)_unreadable.Add(key);
            throw new InvalidDataException("听证卷损坏，原件已保留。",e);
        }
    }
    public void StoreProceedings(HearingArchive books)
    {
        string key=CaseFile(books.World,false);
        books.Validate(_pack.Book.Edition,books.World);
        var bytes=JsonSerializer.SerializeToUtf8Bytes(books,Json);
        if(bytes.Length>12_000_000)throw new InvalidDataException("听证记录已满，本次未覆盖。");
        Atomic(key,bytes);
    }
    public void KeepPaper(HearingArchive books)
    {
        books.Validate(_pack.Book.Edition,books.World);
        var mark=new HearingMark(books.Edition,books.World,books.Current,books.Live);
        Atomic(CaseFile(books.World,true),JsonSerializer.SerializeToUtf8Bytes(mark,Json));
    }
    public bool HasPaper(string world,bool mark=true,bool backup=false)=>Has(CaseFile(world,mark),backup);
    public HearingArchive ReturnToPaper(HearingArchive books,bool backup=false)
    {
        string key=CaseFile(books.World,true);
        try
        {
            var mark=ReadCase<HearingMark>(key,backup);
            return books.RestoreMark(mark);
        }
        catch(Exception e) when(InvalidPaper(e))
        {
            if(!backup)_unreadable.Add(key);
            throw new InvalidDataException("这页听证手动档无法接续。",e);
        }
    }
}
