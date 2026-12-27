using static Nolan.Core.Winter.Politics.WinterPoliticsData;

namespace Nolan.Core.Winter.Politics;

/// <summary>危机中的只读国策。Route 为空的两项为共同首尾，Step 是该项在一次实际路线中的次序。</summary>
public sealed record BanNode(string Id, string Route, int Step, string Name, string Description, string Effect,
    int Days, string State);

internal static class BanTree
{
    internal static BanNode[] Read(RoyalPolitics court)
    {
        var tree = new List<BanNode> { Node(BanOpening, "", 0) };
        foreach (var branch in BanRoutes)
            for (int i = 0; i < branch.Sequence.Length - 1; i++)
                tree.Add(Node(branch.Sequence[i], branch.Id, i + 1));
        tree.Add(Node(BanRoutes[0].Sequence[^1], "", BanRoutes[0].Sequence.Length));
        return [.. tree];

        BanNode Node(Focus focus, string route, int step)
        {
            string state = court.Program.Completed.ContainsKey(focus.Id) ? "done" :
                court.Program.RunningFirst?.Focus.Id == focus.Id ? "running" :
                route != "" && court.Direction != null && route != court.Direction ? "locked" :
                step == 1 && court.Ending == PoliticalEnding.ChooseDirection && court.Disposition != null ? "ready" :
                "future";
            var (description, effect) = Entry(focus.Id);
            return new(focus.Id, route, step, focus.Name, description, effect,
                checked((int)(focus.WorkMinutes / PolicyProgram.Day)), state);
        }
    }

    // 这些试演只改变本次危机的走向和尾声。对白榆的拨款始终查原来的签署记录。
    private static (string Description, string Effect) Entry(string id) => id switch
    {
        "ban-begins" => ("书记官收走议政党的席签，逐一核对出缺名册。", "两槽冻结。待皇帝决定何塞尔的处境。"),
        "ban-return-0" => ("请仍在任的议员回到会场，按新名册发出通知。", "选定复会方向，关闭另外两条路线。"),
        "ban-return-1" => ("白榆的回函交到议长手中，随函附上冬赈原案。", "将原案送回会场，保留此前表决。"),
        "ban-return-2" => ("议长核对已办与未办的条目，重排座次。", "原议员的席位仍按出缺处理。"),
        "ban-return-3" => ("会场重新开门，议事员将原件放回案头。", "保留复会经过，原案不会自动签署。"),
        "ban-local-0" => ("请各城市议会先核对本区的出缺议席。", "选定诸城方向，关闭另外两条路线。"),
        "ban-local-1" => ("各地将候选人和名单版本送到洛维恩。", "收件后等待核验，尚无新代表履职。"),
        "ban-local-2" => ("几份名单意见相左，书记官逐份请地方说明。", "推举暂缓，已出缺的席位继续空缺。"),
        "ban-local-3" => ("议事员圈出待补的席次，附上各地回函。", "保留待补记录，原票不作变更。"),
        "ban-chair-0" => ("由伊蕾娜主持各部会商，核清停在途中的文书。", "选定会商方向，关闭另外两条路线。"),
        "ban-chair-1" => ("各部带来清册、原案和支出凭据。", "汇总各部记录，议会表决另查。"),
        "ban-chair-2" => ("承办人把缺页的出处写明，补齐现存原卷。", "补件随卷呈送，签署权限照旧。"),
        "ban-chair-3" => ("伊蕾娜把核对过的卷宗交回御前。", "保留会商记录，公主不代行签准。"),
        "ban-ending" => ("将白榆原案、何塞尔的处境和所走方向一并存档。", "进入只读尾声，不恢复常规国策。"),
        _ => throw new InvalidOperationException("The prohibition tree has no reading for this focus.")
    };
}
