using Nolan.Core.Winter;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private void OpenTalk(HearingPath? path=null)
    {
        string world=path==null?TrialWorld:CaseWorld;
        int number=path==null?0:_papers.Current;
        void Keep(NegotiationSave mark)=>_saves.SaveTalk(world,number,mark);
        (NegotiationSave? Mark,bool Backup) Read()=>_saves.ResumeTalk(world,number);
        void ReadNext(NegotiationEnding done)
        {
            if(!done.Closed || !done.RealPower)throw new InvalidOperationException("须先走完本次方向。");
            // 只从本次结案的实际合作与失约取材。此页检验终章条件，不转存试演成绩。
            var preview=LaterYears.Trial(done.Cooperated,done.BrokenPromise,done.Direction=="record",lost:done.LostPower);
            OpenNews(preview with{Source="依本次交涉试写"});
        }
        try
        {
            StartNegotiation(path,Keep,Read,ReadNext);
            ShowPage(Place.Negotiation);
        }
        catch(Exception ex)when(BadFile(ex)){Warning("暂不能展开交涉。"+ex.Message);}
    }
}
