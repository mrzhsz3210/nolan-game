using Godot;
using Nolan.Core.Winter;
using Nolan.Game.Interface;
using static Nolan.Core.Winter.WinterTime;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    // 每次重新排一个版面，读取实际 Label 的可见行数，同时核对翻过的正文。
    private sealed record PrintedStory(string Title,string Text,string Art,int Replies=1,SceneView? Live=null);

    private IEnumerable<PrintedStory> ProofSources()
    {
        var b=_book.Book;
        var shown=new HashSet<string>();
        var scenes=new HashSet<string>();
        Dictionary<string,string>[] variants=[
            new(),
            new(){["priority"]="bank",["earlyBank"]="full",["coal"]="wait",["agenda"]="budget",["visit"]="mill",
                ["expedite"]="no",["probe"]="books",["response"]="refer",["retainer"]="oral",["errand"]="records"},
            new(){["bank"]="full",["seal"]="return",["response"]="refer",["consent"]="withdraw",["invitation"]="no",["errand"]="mend"},
            new(){["bank"]="assisted",["yard"]="skip",["tax"]="a",["taxSupport"]="solo",["agenda"]="extra",
                ["deal"]="talk",["response"]="hold",["retainer"]="signed"}
        ];
        foreach(var answers in variants)
        {
            var run=WinterSession.Create(_book,"page-proofs");
            foreach(Role who in Enum.GetValues<Role>())
            {
                if(!run.Start(who).Accepted)throw new InvalidDataException("无法进入本篇");
                while(run.Active!=null)
                {
                    if(!run.Next().Accepted)throw new InvalidDataException("无法继续");
                    var question=run.View().Scene!;
                    scenes.Add(question.Id);
                    string layout=question.Id+question.Body+string.Join("\n",question.Choices.Select(c=>c.Allowed?c.Detail:c.Reason));
                    if(shown.Add(layout))yield return new(question.Title,question.Body,question.Picture,question.Choices.Length,question);
                    string answer=answers.GetValueOrDefault(question.Id)??question.Choices.First(c=>c.Allowed).Id;
                    if(!run.Answer(question.Id,answer).Accepted)throw new InvalidDataException(question.Title);
                }
            }
        }
        if(scenes.Count!=b.Scenes.Length)throw new InvalidDataException("缺少人物篇排版样本");
        foreach(var s in b.Prologue.Concat(b.Afterword).Concat(b.Accession).Concat(b.Amendment).Concat(b.Legacy).Concat(b.Interlude))
            yield return new(s.Title,s.Text,s.Picture);
        foreach(var s in b.Wards)
        {
            yield return new(s.ResidentTitle,s.Resident,s.Picture);
            yield return new(s.VisitorTitle,s.Visitor,s.Picture);
        }
        foreach(var s in b.StreetEndings.Values)
            yield return new(s.Title,s.Text.Replace("{missing}","200").Replace("{received}","800"),s.Picture);
        foreach(var (k,s) in b.Proceedings)
            yield return new(s.Title,s.Text,s.Picture,k is "paper" or "petition"?3:1);
        foreach(var p in Directions)yield return new(p.Title,p.Body,p.Art);
    }

    internal async Task CheckPrintedPages(Action<Control,string> inspect)
    {
        if(!_check || _screen!=Place.Cover)throw new InvalidOperationException("仅在独立排版检查中运行。");
        var before=_root;
        int pages=0,count=0;
        static string Joined(string text)=>string.Concat(text.Where(c=>!char.IsWhiteSpace(c)));
        foreach(var story in ProofSources())
        {
            count++;
            string body="";
            _reading="";
            for(int i=0;;i++)
            {
                _root=this.Put(new Control()).Fill();
                try
                {
                    if(i>15)throw new InvalidDataException(story.Title+" 无法排完");
                    _leaf=i;
                    string key="proof/"+count;
                    var f=Newspaper(key,"冬赈    /    校样",Stamp(0),story.Title,story.Text,story.Art,
                        "收起校样","HideTestSheet",story.Replies,"样本",story.Live?.Id=="tax",story.Live?.Id=="budgetPlan");
                    if(story.Live is {} q)DecisionButtons(f,q,"Choice_",_=>{});
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    foreach(var c in _root.FindChildren("*","Control",true,false).OfType<Control>())inspect(c,story.Title);
                    var label=f.Card.GetNode<Label>("FolioPage");
                    body+=label.Text;
                    pages++;
                    if(i==_leafCount-1)break;
                }
                finally
                {
                    var tmp=_root;_root=before;
                    RemoveChild(tmp);tmp.QueueFree();
                }
            }
            if(Joined(body)!=Joined(story.Text))throw new InvalidDataException("版面缺字或重字 "+story.Title);
        }
        _reading="";_leaf=0;_leafCount=0;
        GD.Print($"PASS winter print proofs {count} versions / {pages} pages / {_book.Book.Scenes.Length} main events");
    }
}
