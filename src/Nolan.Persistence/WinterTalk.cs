using System.Text.Json;
using Nolan.Core.Winter;

namespace Nolan.Persistence;

// 每份卷架一卷一页。仅保存起案和已经点选的操作，日期、价款、局势和答复始终重演。
public sealed partial class WinterSaves
{
    private sealed record NegotiationSlip(string Edition,string World,int Book,NegotiationSave Mark);
    private static string TalkFile(string world,int book)
    {
        if(string.IsNullOrWhiteSpace(world) || world.Length>56 || book<0)
            throw new ArgumentException("交涉原卷标记不符。");
        return "paper-talk-"+world+"-"+book;
    }
    public void SaveTalk(string world,int book,NegotiationSave mark)
    {
        string key=TalkFile(world,book);
        if(book==0 && mark.Source!=null)throw new ArgumentException("独立演练不能收录别卷的口供。");
        var verified=WinterNegotiation.Restore(mark);
        var slip=new NegotiationSlip(_pack.Book.Edition,world,book,verified.Save);
        var bytes=JsonSerializer.SerializeToUtf8Bytes(slip,Json);
        if(bytes.Length>2_000_000)throw new InvalidDataException("本次交涉的留档内容过长。");
        Atomic(key,bytes);
    }
    public (NegotiationSave? Mark,bool Backup) ResumeTalk(string world,int book)
    {
        var key=TalkFile(world,book);
        try
        {
            if(LoadTalk(world,book) is { } saved)return (saved,false);
        }
        catch(InvalidDataException) when(Has(key,true))
        {
            // 另读上一份。直到玩家亲自留档，磁盘上的坏页与前一页都保持原状。
        }
        return Has(key,true)?(LoadTalk(world,book,true),true):(null,false);
    }

    public NegotiationSave? LoadTalk(string world,int book,bool backup=false)
    {
        string key=TalkFile(world,book);
        if(!Has(key,backup))return null;
        try
        {
            var slip=ReadCase<NegotiationSlip>(key,backup);
            if(slip.Edition!=_pack.Book.Edition || slip.World!=world || slip.Book!=book || slip.Mark==null ||
                book==0 && slip.Mark.Source!=null)throw new InvalidDataException("交涉页的来源与当前卷册不符。");
            return WinterNegotiation.Restore(slip.Mark).Save;
        }
        catch(Exception e)when(InvalidPaper(e))
        {
            if(!backup)_unreadable.Add(key);
            throw new InvalidDataException("危机交涉页无法重演，原件已保留。",e);
        }
    }
}
