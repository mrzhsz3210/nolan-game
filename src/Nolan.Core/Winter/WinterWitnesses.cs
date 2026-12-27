using static Nolan.Core.Winter.WinterTime;

namespace Nolan.Core.Winter;

internal static partial class WinterReading
{
    // 原始行动记在所在的剧本中，只有送到本人手里的回信、清单或礼物才能进入人物的档案。
    internal static bool Offstage(string? id) => id is "shift" or "credit" or "foyer" or "chalk" or "noticeMap" or "ribbon";
    internal sealed record Correspondence(int Arrived, string Author, string Headline, string Account, string Line);
    internal static Correspondence? Received(WinterFacts f)
    {
        int when=f.Part.Role switch
        {
            Role.Ilena=>At(1224,9),Role.Karla=>At(1220,9),Role.Celestin=>At(1228,12),Role.Mathilde=>At(1231,18),
            _=>int.MaxValue
        };
        if(f.Part.Minute<when)return null;
        switch(f.Part.Role)
        {
            case Role.Ilena when f.Has("foyer"):
                int inner=f.Is("foyer","inside")?12:6;
                return new(when,"白榆市府","候领处的长凳",
                    $"学校借出长凳 4 条，门厅 {inner} 席，廊下 {12-inner} 席。等候用的座位不作签领数，也不算临时食宿。",
                    "市府还交回一张借据，四条长凳。"+(inner==12?"门厅炉子跟前，挤出了十二个位子。":"门厅和廊下各坐六个人。"));
            case Role.Karla when f.Has("chalk"):
                bool time=f.Is("chalk","hours");
                return new(when,"铎林夜校","一张明信片",
                    $"新添 4 条关于{(time?"候工时数":"每日工钱")}的追问。工友共用一张明信片，未据此增加联络人数。",
                    time?"铎林夜校寄来了四个问题。头一个问，谁有权叫我在厂门口站一整天？":
                         "铎林夜校寄来了四个问题。头一个问，站上一天，家里吃什么？");
            case Role.Celestin when f.Has("noticeMap"):
                bool slip=f.Is("noticeMap","pocket");
                return new(when,"受理处","补登记窗口的路",
                    slip?"受理处画了 8 张便携小图，备在窗口。未使用委托人的原图。":"巡街人张贴 2 幅大图，货站和旧货棚各一幅。未注明住户。",
                    slip?"受理处捎信来，说有八张新画的指路条。给他的这一张，角上也画了一盏灯。":
                         "受理处的来信说，两张新图已经贴在路上。货站一张，旧货棚一张。");
            case Role.Mathilde when f.Has("ribbon"):
                bool flowers=f.Is("ribbon","flowers");
                return new(when,"路易泽","缎带的去处",
                    flowers?"一截旧缎带，做成两朵鞋花。礼物记在日记里，纸封里的钱没动。":"一截旧缎带，裁了六条书签。礼物记在日记里，纸封里的钱没动。",
                    flowers?"路易泽送了她两朵缎花，往旧舞鞋上一比，大小正合适。":"日记后一翻，掉下来六条缎带书签。路易泽说够用到明年这时候。");
            default:return null;
        }
    }
}
