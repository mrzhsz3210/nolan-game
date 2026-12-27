using Nolan.Core.Winter.Office;
using Nolan.Core.Winter.Politics;

namespace Nolan.Core.Winter;

// 两项都从已封卷的冬赈复盘进入。试算不会写回某人的情报、任期、议席和原先的收讫簿。
public sealed record WinterSurveyResult(int? Received,int? Needy,CityPoliticalView[] Towns);
public enum SupportingFiles { Recorded, Receipt, Note, Both, MissingReceipt }
public enum InquiryOffice { BeforeBreak, Special, Ordinary, Withdrawn }

public sealed partial class WinterSession
{
    private WinterFacts? ReviewConditions()=>Active==null &&
        _save.Finished.FirstOrDefault(x=>x.Role==Role.Ilena) is {} c?Facts(c):null;

    public WinterSurveyResult? Sentiment(string poll="official",int? alternativeReceived=null,int? alternativeShortfall=null)
    {
        if(ReviewConditions() is not {} f)return null;
        int? count=alternativeReceived??(f.Office.Verified?f.Office.Delivered:null);
        int wages=alternativeShortfall??f.Market.ShortHomes;
        var rows=WinterCabinet.CityPolitics(f.Today,f["visit"],f["print"],f["network"],f["release"],
            f["argument"],"Oswin",poll,WinterReading.Received(f)==null?"":f["chalk"],new(count,wages));
        return new(count,wages,rows);
    }

    public ElmVoteView? ReviewFreight(SupportingFiles sample, InquiryOffice office,params string[] steps)
    {
        if(ReviewConditions() is not {} f)return null;
        if(!Enum.IsDefined(sample) || !Enum.IsDefined(office))throw new ArgumentOutOfRangeException(nameof(sample));
        var prior=new ElmVoteInput(f["deal"],
            OrderAwarded:sample is SupportingFiles.Receipt or SupportingFiles.Both or SupportingFiles.MissingReceipt,
            ReceiptKept:sample is SupportingFiles.Receipt or SupportingFiles.Both,
            AgreementKept:sample is SupportingFiles.Note or SupportingFiles.Both or SupportingFiles.MissingReceipt,
            Broken:office!=InquiryOffice.BeforeBreak,Chair:office!=InquiryOffice.Withdrawn,
            Mandate:office==InquiryOffice.Special,AllowWithdrawal:true);
        return WinterOffice.LastVote(prior,steps);
    }
}
