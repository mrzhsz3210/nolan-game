using Nolan.EmpireEconomy;

namespace Nolan.Practice;

// 练习三。在高负荷、带教和偿债尚未结束时保存。例子只写自己新建的工作目录。
internal static class Checkpoint
{
    public static void Run(int end)
    {
        const int at = 40;
        if (end <= at || end > NationalEngine.Horizon) throw new ArgumentOutOfRangeException(nameof(end));
        Console.WriteLine($"\n03  第 {at} 期存盘  ·  续算到第 {end} 期");
        var source = new NationalEngine(Presets.All["training"]);
        var current = source.Through(at).Last();
        var factory = current.Cities.Single(c => c.Name == "铎林").Firms[6];
        if (factory.Trainees <= 0 || factory.Fatigue <= 0)
            throw new InvalidDataException("没有覆盖尚在培训或恢复的工场");
        Console.WriteLine($"铎林机械业在训 {factory.Trainees} 人，当前疲劳 {factory.Fatigue:P2}");

        string folder = Path.Combine(AppContext.BaseDirectory, "practice-saves");
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, $"training-{at}-{Guid.NewGuid():N}.json");
        File.WriteAllText(file, source.Save());
        var resumed = NationalEngine.Resume(File.ReadAllText(file));
        if (resumed.ClosedThrough != at) throw new InvalidDataException("恢复到了错误的月份");

        // 查阅用的副本可以改动。清空它的现金，不应改变引擎内部的下一月。
        resumed.Snapshot().Cash.Clear();
        for (int month = at + 1; month <= end; month++)
        {
            var actual = source.Advance(month);
            var replay = resumed.Advance(month);
            if (!actual.Payments.SequenceEqual(replay.Payments) ||
                !actual.Shipments.SequenceEqual(replay.Shipments) ||
                !actual.Foreign.SequenceEqual(replay.Foreign))
                throw new InvalidDataException($"第 {month} 期的收付、交货或入料不一致");
        }
        if (source.Save() != resumed.Save()) throw new InvalidDataException("期末完整存档不一致");
        Console.WriteLine($"连续 {end-at} 个月的流水相同，期末存档一致。月末存档在程序输出目录的 practice-saves 下。");
    }
}
