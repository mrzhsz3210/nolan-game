using Godot;
using Nolan.Core.Winter;
using Nolan.Game.Interface;
using static Nolan.Core.Winter.WinterTime;
using static Nolan.Game.Interface.Ui;
using Align=Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private Place _careerReturn;
    private Role _careerWho;
    private void OpenCareer(Role role)
    {
        if(!_play.IsDone(role))return;
        _careerWho=role;
        _careerReturn=_screen;
        ShowPage(Place.Career);
    }
    private void MarkNote(int i)
    {
        _page=Math.Clamp(i,0,_play.Career(_careerWho)!.Notes.Length-1);Refresh();
    }
    private void Career()
    {
        var life=_play.Career(_careerWho)!;
        var person=_book.Person(_careerWho);
        var notes=life.Notes;
        var item=notes[_page];
        var reading=item.Original;
        Art(_root,reading?.Illustration??person.Painting,0,0,W,H);
        Shade(_root,0,0,W,H,new Color(Dark,.95f),new Color(Dark,.68f));
        const float edge=43;
        float width=W-2*edge,top=150,hh=H-top-66;
        Txt(_root,"帝国历史档案    /    人物生涯",17,Gold,edge,19,463,39,_ui.Bold);
        Fitted(_root,person.Full+"    ·    "+life.Title,28,Paper,edge,61,width-458,58,_ui.Serif);
        Btn(_root,"LifeBack",_careerReturn==Place.Inspect?"回到档案":"回到封卷",W-edge-153,34,153,45,Back);
        Txt(_root,$"{Date(life.First):yyyy.M.d}    —    {Date(life.Last):yyyy.M.d}   /   本卷",16,Lichen,W-edge-412,86,412,33,_ui.Bold,Align.Right);
        Line(_root,edge,127,width,Ochre);
        float left=Math.Clamp(width*.34f,377,563);
        int per=Math.Clamp((int)((hh-82)/58),6,9);
        int page=_page/per,pages=(notes.Length+per-1)/per;
        float pitch=(hh-72)/per;
        int first=page*per;
        for(int i=first;i<Math.Min(notes.Length,first+per);i++)
        {
            int at=i;
            var piece=notes[at];
            var row=Btn(_root,"Life_"+i,"",edge,top+pitch*(i-first),left,pitch-6,
                ()=>MarkNote(at),i==_page?Tone.Selected:Tone.Plain,16,piece.Heading);
            Txt(row,Date(piece.Minute).ToString("MM / dd"),15,i==_page?Gold:Lichen,14,0,88,pitch-6,_ui.Bold);
            Fitted(row,piece.Heading,17,Paper,108,0,left-133,pitch-6);
            if(i==_page)Mat(row,Gold).At(0,0,4,pitch-6);
        }
        Nav(_root,edge,top+hh-53,193,page,pages,n=>MarkNote(n*per),"LifeDir");
        Txt(_root,"本篇原件选录",15,Soft,edge+204,top+hh-58,left-216,47,null,Align.Right);

        float w=width-left-25,body=w-72;
        var file=Sheet(_root,Cream,Ochre,2).At(edge+left+25,top,w,hh);
        Mat(file,Clear,InkRule).At(7,7,w-14,hh-14);
        Fitted(file,item.Origin,16,Fern,36,17,w-363,44,_ui.Bold);
        Txt(file,Stamp(item.Minute),16,InkRed,w-319,17,283,44,_ui.Serif,Align.Right);
        Line(file,36,69,body,InkRule);
        Fitted(file,item.Heading,30,Charcoal,36,84,body,55,_ui.Serif);
        int count=Passage(file,"career/"+life.Who+"/"+_page,item.Body,19,36,155,body,hh-299,6);
        if(count>1)LeafNav(file,36,hh-134,"LifeLeaf");
        if(reading!=null)
            Btn(file,"LifeRead","回看当时的原件    ›",w-235,hh-134,197,41,()=>{ReadRole(_careerWho);_entry=reading;Refresh();},Tone.Plain,16);
        Line(file,36,hh-80,body,InkRule);
        Txt(file,$"第 {_page+1} 件   /   共 {notes.Length} 件",15,Fern,36,hh-67,210,37,_ui.Bold);
        if(_page>0)Btn(file,"LifePrev","前一件",w-287,hh-67,116,39,()=>MarkNote(_page-1));
        if(_page+1<notes.Length)Btn(file,"LifeNext","后一件",w-159,hh-67,121,39,()=>MarkNote(_page+1),Tone.Selected);
        Fitted(_root,"↑ ↓ 逐件查阅    ·    仅保留本篇当时收到的材料。原报和后到的更正可分别回看。",15,Soft,edge,H-54,width,35);

    }
}
