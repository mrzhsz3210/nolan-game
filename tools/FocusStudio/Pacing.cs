using Nolan.Core.Focus;

// Capacity sensitivity with the real queue and slot transitions. Never used by the player.
static class Pacing
{
    public static object Compare(Node[] nodes, string tree, Tuning settings)
    {
        var sample = Examples.Build(nodes, tree, tree == "卡拉" ? "成立" : "开局", settings);
        var def = nodes.Where(n => n.Tree == tree).ToDictionary(n => n.Id);
        bool Development(Node n) => tree switch
        {
            "奥斯温" => n.Branch is "帝国工业化" or "交通与基础设施" or "农业与乡村" or "财政与商业" or
                "魔力与科学" or "教育与社会民生" or "皇权与国家治理" or "跨领域联合国策",
            "伊蕾娜" => n.Branch is "教育与人才培养" or "社会保障与民生" or "行政体系改革" or
                "地方治理" or "劳动与社会关系" or "行政监督与纠错",
            _ => n.Id.Length == 3 && "著报组会助".Contains(n.Id[0]) && char.IsDigit(n.Id[1])
        };
        var history = new (string id, string date)[]{("K15","1031-11-01"),("K16","1032-03-01"),("K17","1033-09-01"),("K18","1034-02-15"),
            ("K19","1034-11-01"),("K20","1034-11-01"),("K21","1034-11-01"),("K22","1034-11-01"),("K23","1034-11-01"),
            ("K26","1035-05-01"),("K27","1035-08-01"),("K28","1035-08-01"),("K29","1036-04-01")};
        var pool = def.Values.Where(n => Development(n) && n.Kind is "常规" or "亲办" or "部门").ToArray();
        string[] dates = tree == "卡拉" ? ["1032-01-01", "1033-07-01", "1035-11-01", "1037-06-01"] :
            ["1030-01-01", "1031-01-01", "1032-01-01", "1033-07-01", "1035-11-01"];
        object Trial(int rest, bool shortFirst)
        {
            var run = new FocusSession(nodes, tree, settings);
            foreach (var cmd in sample) run.Apply(cmd);
            var outputs = new List<int>();
            var waiting = new List<int>();
            var turns = new Dictionary<string, int>();
            int i = 0;
            for (; i < 3900 && !run.Ended; i++)
            {
                if (run.Pending is { } prompt)
                {
                    if (prompt.Allowed.Length == 0) throw new InvalidOperationException(prompt.Id + " 没有可用选项");
                    run.Apply(new("answer", prompt.Id, prompt.Allowed[0]));
                    i--; continue;
                }
                if (run.Day == dates[outputs.Count])
                {
                    outputs.Add(pool.Count(n => n.Kind != "部门" && run.Done.Contains(n.Id)));
                    if (outputs.Count == dates.Length) break;
                }
                if (tree == "卡拉")
                {
                    if (run.Day == "1033-09-01") run.Apply(new("fact", "金融来报", 1));
                    if (run.Day == "1034-11-01") run.Apply(new("fact", "冬季受压", 1));
                    if (run.Day == "1035-03-07") run.Apply(new("fact", "公开恢复", 1));
                    if (run.Day == "1036-04-01") run.Apply(new("fact", "冲突来报", 1));
                    foreach (var (id, date) in history)
                    {
                        if (string.CompareOrdinal(run.Day, date) >= 0 && run.Inspect(def[id]).CanStart)
                            run.Apply(new("start", id));
                    }
                }
                waiting.RemoveAll(v => v <= i);
                if (i % 7 == 0)
                {
                    foreach (var n in pool.Where(n => n.Kind == "部门" && run.Inspect(n).CanStart)) run.Apply(new("start", n.Id));
                    while (run.Jobs.Count(w => w.Slot >= 0) + waiting.Count < run.Slots)
                    {
                        var candidates = pool.Where(n => n.Kind != "部门" && run.Inspect(n).CanStart);
                        if (tree == "卡拉")
                        {
                            // Preserve a free slot at the next actual historical appointment.
                            var appointment = history.FirstOrDefault(x => !run.Done.Contains(x.id) && !run.Jobs.Any(j => j.Id == x.id));
                            if (appointment.id != null)
                            {
                                int left = DateOnly.ParseExact(appointment.date, "yyyy-MM-dd").DayNumber - DateOnly.ParseExact(run.Day, "yyyy-MM-dd").DayNumber;
                                bool otherFree = run.Jobs.Count == 0 || run.Jobs.Any(j => j.Duration - j.HalfDays / 2 <= left);
                                if (!otherFree || appointment.id is "K27" or "K28") candidates = candidates.Where(n => n.Days <= left);
                            }
                        }
                        var next = candidates.OrderBy(n => shortFirst ? n.Days : turns.GetValueOrDefault(n.Branch)).ThenBy(n => n.Id, StringComparer.Ordinal).FirstOrDefault();
                        if (next == null) break;
                        run.Apply(new("start", next.Id));
                        turns[next.Branch] = turns.GetValueOrDefault(next.Branch) + next.Days;
                    }
                }
                int before = run.Jobs.Count(w => w.Slot >= 0);
                run.Apply(new("days", "", 1));
                for (int j = run.Jobs.Count(w => w.Slot >= 0); j < before; j++) waiting.Add(i + 1 + rest);
            }
            return new
            {
                rest,
                shortFirst,
                outputs,
                departments = pool.Count(n => n.Kind == "部门" && run.Done.Contains(n.Id)),
                unresolved = pool.Count(n => !run.Done.Contains(n.Id) && n.Facts.Any()),
                day = run.Day
            };
        }
        return new { dates, rows = new[] { Trial(0, false), Trial(7, false), Trial(21, false), Trial(0, true) } };
    }
}
