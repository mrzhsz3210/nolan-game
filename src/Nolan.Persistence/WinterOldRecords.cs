using System.Text.Json;
using Nolan.Core.Winter;
using Nolan.Core.Winter.Politics;

namespace Nolan.Persistence;

/// <summary>两篇共享一份已发出的答复。独立推演没有回写冬赈正卷的接口。</summary>
public sealed record PaperDecision(string Edition,string World,string Choice);

public sealed partial class WinterSaves
{
    private static string DossierKey(string id)
    {
        if(string.IsNullOrWhiteSpace(id) || id.Length>64)throw new InvalidDataException("旧案缺少历史编号。");
        return "dossier-"+id;
    }
    public string ReadDecision(string id)
    {
        string key=DossierKey(id);
        if(!Has(key))return "";
        var file=Resolve(key);
        if(new FileInfo(file).Length>2048)throw new InvalidDataException("旧案回执超过单据大小。");
        try
        {
            var receipt=JsonSerializer.Deserialize<PaperDecision>(File.ReadAllBytes(file),Json);
            if(receipt is null || receipt.World!=id || receipt.Edition!=_pack.Book.Edition ||
                !WinterCabinet.OldFile(receipt.Choice,5).Delivered)
                throw new InvalidDataException("旧案回执的篇章不符。");
            return receipt.Choice;
        }
        catch(Exception e)when(e is ArgumentException or JsonException)
        {
            throw new InvalidDataException("旧案回执损坏。",e);
        }
    }
    public void FileDecision(string id,string choice)
    {
        if(choice=="" || !WinterCabinet.OldFile(choice,5).Delivered)
            throw new InvalidDataException("尚未发出答复。");
        string actual=ReadDecision(id);
        if(actual==choice)return;
        if(actual!="")throw new InvalidDataException("本历史已有答复。请在另一份历史中重新决定。");
        var receipt=new PaperDecision(_pack.Book.Edition,id,choice);
        Atomic(DossierKey(id),JsonSerializer.SerializeToUtf8Bytes(receipt,Json),createOnly:true);
    }
}
