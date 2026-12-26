using Nolan.Core.Assembly;
using Nolan.Core.Narrative;
using Nolan.Core.Simulation;
using static Nolan.Core.Assembly.AssemblyMatter;

internal static class Demo
{
    public static void Run()
    {
        var session = new SimulationSession("印刷所夜班", "外地报贩", new Dictionary<string, int> { ["印数"] = 10 },
            [new("调整印数", CharacterPresent: false, OpenToPlayer: true,
                [new("加印三捆", true, [new("印数", 3)]), new("减印两捆", true, [new("印数", -2)])])],
            [new("dispatch", "发货单", "本批报纸已发出。"), new("log", "夜班内部记录", "本班调整了印数。")]);

        if (session.ScheduleChoice("调整印数", "step-1", delayMinutes: 10, order: 1) != ChoiceResult.Accepted)
            throw new InvalidOperationException("演示选择预约失败。");
        session.Schedule("投递发货单", delayMinutes: 10, order: 2);
        session.AdvanceTo(30);
        var waiting = session.Capture();
        var view = session.Query();
        var prompt = view.Pending ?? throw new InvalidOperationException("未停在演示选择。");

        Console.WriteLine($"【调试】{view.ChapterId}（合成示例）。从第 {waiting.Timeline.CurrentMinute} 分钟的同一等待快照分两次演示。");
        Console.WriteLine($"【角色查询】本篇人物是{view.CharacterId}，{(prompt.CharacterPresent ? "在" : "不在")}印刷所。" +
                          $"玩家代夜班编辑选择「{string.Join("」或「", prompt.OptionIds)}」。");
        foreach (string option in prompt.OptionIds)
        {
            var branch = SimulationSession.Restore(waiting);
            IPlayerChoices player = branch;
            if (player.Choose(prompt.DefinitionId, prompt.InstanceId, option) != ChoiceResult.Accepted)
                throw new InvalidOperationException("演示选择结算失败。");

            var before = player.Query();
            var task = branch.AdvanceNext();
            if (task?.InstanceId != "投递发货单" || !branch.Receive(before.CharacterId, "dispatch"))
                throw new InvalidOperationException("发货单投递失败。");
            var after = player.Query();
            string visibility = after.Materials.ContainsKey("log") ? "可见" : "不可见";
            Console.WriteLine($"【调试】选「{option}」，印数 {waiting.Narrative.Metrics["印数"]} → " +
                              $"{branch.Capture().Narrative.Metrics["印数"]} 捆。第 {task.DueMinute} 分钟接着{task.InstanceId}，夜班内部记录对报贩{visibility}。");
            Console.WriteLine($"【角色查询】报贩收件前可见 {before.Materials.Count} 份材料，收件后可见 " +
                              $"{after.Materials.Count} 份《{after.Materials["dispatch"].Title}》。");
        }

        ShowQuorum();
    }

    private static void ShowQuorum()
    {
        var roster = new AssemblyRoster(Enumerable.Range(1, 45).Select(i =>
            new AssemblySeat($"s{i}", SeatKind.Ordinary, i <= 29 ? $"m{i}" : null)));
        Console.WriteLine($"【调试】议会法定 {roster.StatutorySeatCount} 席，在任 {roster.IncumbentCount} 人。" +
                          $"普通事项需 {roster.RequiredAttendance(Ordinary)} 人，" +
                          $"重大制度改革需 {roster.RequiredAttendance(MajorInstitutionalReform)} 人出席。");
        foreach (int count in new[] { 22, 23 })
        {
            var attendance = roster.CheckAttendance(Enumerable.Range(1, count).Select(i => $"m{i}"));
            string Status(AssemblyMatter matter) => attendance.HasQuorum(matter) ? "达标" : "不足";
            Console.WriteLine($"【调试】实到 {attendance.PresentCount} 人，普通事项{Status(Ordinary)}，" +
                              $"重大制度改革{Status(MajorInstitutionalReform)}。");
        }
    }
}
