using Godot;
using Nolan.Core.Winter;
using Nolan.Game.Interface;
using static Nolan.Core.Winter.WinterTime;
using static Nolan.Game.Interface.Ui;
using Align = Godot.HorizontalAlignment;

namespace Nolan.Game.Winter;

public partial class WinterGame
{
    private string _visit="";
    private static readonly string[] PartsOfDay=["清晨","上午","中午","下午","晚上"];
    private static int PartNumber(int minute)=>(minute/60%24) switch
    {
        <9=>0,<12=>1,<15=>2,<18=>3,_=>4
    };
    private static string Period(int minute)=>PartsOfDay[PartNumber(minute)];
    private static string Where(SceneView e)=>e.Id switch
    {
        "diary"=>"温特家  ·  饭厅","proof"=>"货站街  ·  厂舍","consent"=>"事务所  ·  会客室",
        "return"=>"货站街  ·  路灯下","knock"=>"温特家  ·  走廊","shop"=>"市集  ·  裁缝店",
        "errand"=>"白榆  ·  市集路口","records"=>"市集  ·  唱片铺","weekbook"=>"温特家  ·  自己的房间",
        "keys"=>"温特家  ·  家务间","packet"=>"温特家  ·  饭厅","freeHour"=>"白榆  ·  舞蹈教室",
        "afternoon"=>"白榆  ·  邮局门前","treat"=>"市集  ·  点心铺","dance"=>"温特家  ·  娱乐室",
        _=>e.Heading.Split('/')[^1].Trim()
    };
    private void TimeStrip(Control parent,int minute,float x,float y,float width)
    {
        int phase=PartNumber(minute);
        for(int i=0;i<5;i++)
        {
            float w=width/5;
            var c=i==phase?Gold:i<phase?Lichen:Dull;
            Txt(parent,PartsOfDay[i],16,c,x+i*w,y,w-6,32,i==phase?_ui.Bold:null,Align.Center);
            Mat(parent,i<=phase?c:Rule).At(x+i*w,y+39,w-6,i==phase?4:2);
        }
    }

    private string _reading="";
    private int _leaf,_leafCount;
    private void PageTo(int number)
    {
        _leaf=Math.Clamp(number,0,Math.Max(0,_leafCount-1));Refresh();
    }

    // 在段落或句末换页，不截掉决定前的最后一句。字宽由实际运行平台的中文字形决定。
    private int Passage(Control card,string name,string text,int font,float x,float y,float width,float space,int leading)
    {
        if(name!=_reading){_reading=name;_leaf=0;}
        var rest=text.Trim();
        bool Fits(string t)=>ParagraphHeight(t,font,width-9,leading)<=space-12;
        if(!Fits(rest) && font>=19 && ParagraphHeight(rest,font-1,width-9,leading)<=space-12)font--;
        List<string> leaves=[];
        while(!Fits(rest))
        {
            int a=1,b=rest.Length;
            while(a+1<b)
            {
                int mid=(a+b)/2;
                if(Fits(rest[..mid]))a=mid;else b=mid;
            }
            int pos=a;
            for(int i=a-1;i>=a*.55f;i--)
            {
                if(rest[i]=='\n'){pos=i+1;break;}
                if(pos==a && "。！？…".Contains(rest[i]))
                {
                    pos=i+1;
                    if(pos<rest.Length && "」”’".Contains(rest[pos])) pos++;
                }
            }
            leaves.Add(rest[..pos].TrimEnd());
            rest=rest[pos..].TrimStart();
        }
        if(rest!="")leaves.Add(rest);
        if(leaves.Count==0)leaves.Add("");
        _leafCount=leaves.Count;_leaf=Math.Clamp(_leaf,0,leaves.Count-1);
        Para(card,leaves[_leaf],font,Charcoal,x,y,width,space,null,leading).Name="FolioPage";
        return _leafCount;
    }

    private void LeafNav(Control card,float x,float y,string prefix="Leaf")
    {
        Btn(card,prefix+"Prev","‹  前页",x,y,95,39,()=>PageTo(_leaf-1),Tone.Plain,15,"向左翻页",_leaf>0);
        Txt(card,$"{_leaf+1}  /  {_leafCount}",15,Olive,x+97,y,79,39,_ui.Bold,Align.Center);
        Btn(card,prefix+"Next","后页  ›",x+176,y,95,39,()=>PageTo(_leaf+1),Tone.Selected,15,"向右翻页",_leaf+1<_leafCount);
    }

    private float ParagraphHeight(string text,int size,float w,int leading)
    {
        // 与 Label 的 WordSmart 同步。导出程序即使缺少语言分词资料，也要按字形安全折行。
        const TextServer.LineBreakFlag wrap = TextServer.LineBreakFlag.Mandatory | TextServer.LineBreakFlag.WordBound |
            TextServer.LineBreakFlag.Adaptive | TextServer.LineBreakFlag.TrimStartEdgeSpaces |
            TextServer.LineBreakFlag.TrimEndEdgeSpaces;
        // 空白段落也占一行，尤其是未随卷收到的那一张附件。
        float line=_ui.Body.GetHeight(size);
        float height=0;
        foreach(var para in text.Split('\n'))
        {
            float measured=string.IsNullOrWhiteSpace(para)?line:_ui.Body.GetMultilineStringSize(para,Align.Left,w,size,-1,wrap).Y;
            height+=Math.Max(line,measured)+Math.Max(1,Mathf.Ceil(measured/line))*leading;
        }
        return height+text.Count(c=>c=='\n')*3;
    }
}
