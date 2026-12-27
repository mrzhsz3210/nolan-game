using System.Collections.Immutable;
using Nolan.Core.Winter.Politics;

namespace Nolan.Core.Winter;

/// <summary>独立的终局试演。将不可逆决定前的同一份历史分给玩家或系统，原议事录只读。</summary>
public sealed record WinterJunction(EndingWorkshop Original, ImmutableArray<string> Before,
    ImmutableArray<string> Continued, EndingWorkshop Next, Attainment Record)
{
    public static WinterJunction Continue(string[] previous, bool automatic)
    {
        var sealedRoom=WinterCabinet.Endings(previous);
        if (!sealedRoom.Closed || sealedRoom.Route=="open") throw new InvalidOperationException("请先完成一条终局。");
        int gate=Array.IndexOf(previous,"confirm");
        if (gate<1) throw new InvalidOperationException("没有可恢复的签署前节点。");
        var before=previous.Take(gate).ToImmutableArray();
        var result=before;
        var next=WinterCabinet.Endings(result.ToArray());
        if(automatic)
        {
            // 保留起点之前的实际建党、交涉、签署等。受理中的追加案才需要接手。
            foreach(string id in new[]{"cancel","other","decline","debate","sign"})
            {
                if(next.Choices.All(x=>x.Id!=id))continue;
                result=result.Add(id);
                next=WinterCabinet.Endings(result.ToArray());
            }
        }
        return new(sealedRoom,before,result,next,HistoryRules.Oswin("separate",automatic?OswinOutcome.Delegated:
            sealedRoom.Route=="one"?OswinOutcome.OneParty:OswinOutcome.Banned));
    }
}
