using Nolan.Core.Focus;

// Reproducible editor examples. Each entry is an ordinary command, including external facts.
static class Examples
{
    public static List<Order> Build(Node[] nodes, string tree, string route, Tuning? tuning = null)
    {
        var list = new List<Order>();
        var run = new FocusSession(nodes, tree, tuning);
        DateOnly Today() => DateOnly.ParseExact(run.Day, "yyyy-MM-dd");
        void Send(Order command)
        {
            try { run.Apply(command); }
            catch (Exception e) { throw new ArgumentException($"{run.Day} · {command.Id} · {e.Message}"); }
            list.Add(command);
        }
        void Wait(int days)
        {
            var end = Today().AddDays(days);
            while (Today() < end || run.Pending != null)
            {
                if (run.Pending is { } p)
                {
                    int index = p.Id == "K29" && route is "终局" or "再议" ? (route == "终局" ? 2 : 1) : p.Allowed[p.Group % p.Allowed.Length];
                    Send(new("answer", p.Id, index));
                }
                else
                {
                    if (run.Ended) break;
                    Send(new("days", "", end.DayNumber - Today().DayNumber));
                }
            }
        }
        void To(string date)
        {
            int days = DateOnly.ParseExact(date, "yyyy-MM-dd").DayNumber - Today().DayNumber;
            if (days < 0) throw new ArgumentException($"当前工期赶不上 {date}，请调整试排");
            Wait(days);
        }
        void Fact(string id) => Send(new("fact", id, 1));
        void Start(string id) => Send(new("start", id));
        void Do(params string[] ids)
        {
            foreach (var id in ids)
            {
                Start(id);
                Wait(run.Jobs.Single(w => w.Id == id).Duration);
            }
        }
        if (tree == "奥斯温")
        {
            Do("Writ"); Start("Works"); Start("Bank"); Send(new("queue", "Academy"));
            To("1028-06-18");
            if (route == "取缔")
            {
                Do("WG09", "WG10", "WG11", "WG12");
                Fact("议政党取缔生效"); Send(new("crisis", "", 1)); Wait(14);
                return list;
            }
            Start("WT01"); Start("WG01");
            if (route == "途中") Send(new("days", "", 56));
            else Wait(56);
            if (route is "修宪" or "北进" or "两令")
            {
                Fact("选务来文"); Do("WVote"); To("1031-06-18"); Start("WCabinet");
                if (route == "修宪") { Send(new("days", "", 84)); return list; }
                Wait(84);
                To("1035-11-06"); Fact("听证闭幕");
                if (route == "两令")
                {
                    Fact("议会续查通过"); Fact("续查决议送达"); Fact("已签封存令");
                    Fact("调卷令抵档"); Wait(1); Fact("封存令抵档");
                }
                else
                {
                    To("1036-02-20"); Fact("未发生两令冲突"); Fact("北进争议爆发");
                }
                To("1036-11-12"); Fact("交接议程"); Fact(route == "两令" ? "被迫退位" : "主动退位");
                Fact("文书备妥"); Fact("亲署资格"); Send(new("crisis", "", 1)); Do("WSign");
                Fact("用玺载时"); Fact("法院核验"); Fact("议会登记"); Fact("所载时刻已到");
            }
        }
        else if (tree == "伊蕾娜")
        {
            Do("ISurvey"); To("1028-02-12"); Do("IMeet", "IHome");
            Fact("户籍办法签发"); Wait(5); Fact("白榆依据生效"); Wait(3); Fact("白榆收到依据");
            To("1028-06-01"); Fact("建制当月首次接洽"); Start("IE01"); Start("IE06");
            To("1028-07-18");
            if (route == "交接")
            {
                Start("IA01"); Start("IA05"); Wait(42);
                Start("IAD1"); Start("IAD3"); Wait(28);
                Start("IA02"); Start("IA06"); Wait(49);
                Start("IA03"); Start("IA07"); Wait(56);
                Do("IAD2", "IA04", "IA09", "IA10", "IAD5", "IA11", "IA16");
            }
        }
        else
        {
            Do("K01", "早02", "K02", "早03", "K03", "K04", "早01");
            To("1028-10-16");
            Do("K05", "K06", "K07", "K08");
            To("1029-07-01"); Fact("春季会面"); Do("K09", "K10");
            To("1030-08-14"); Do("K11", "K12", "K13");
            To("1031-07-07");
            if (route == "成立") { Start("K14"); Send(new("days", "", 56)); return list; }
            Do("K14");
            To("1031-11-01"); Do("K15"); To("1032-03-01"); Do("K16");
            To("1033-09-01"); Fact("金融来报"); Do("K17");
            To("1034-02-15"); Do("K18");
            To("1034-11-01"); Fact("冬季受压");
            if (route == "地下")
            {
                Fact("地下"); Start("K19"); Start("K20"); Wait(35); Start("K21"); Wait(7);
                Start("K24"); Wait(28); Start("K22"); Wait(14); Start("K25"); Wait(14); Do("K23");
            }
            else Do("K19", "K20", "K21", "K22", "K23");
            Fact("公开恢复");
            if (route is "地下" or "受限") return list;
            To("1035-05-01"); Do("K26"); To("1035-08-01"); Start("K27"); Start("K28"); Wait(28);
            To("1035-11-07"); Fact("会后谈话"); To("1036-03-31"); Fact("冲突来报");
            if (route == "终局") Fact("冲突高潮");
            Do("K29");
            if (route == "终局") return list;
            if (route == "再议") { To("1036-06-01"); Fact("冲突高潮"); return list; }
            To("1036-07-01"); Fact("危机波及"); Send(new("crisis", "", 1)); Wait(42);
            To("1037-06-01"); Fact("大选结束"); Start("K33"); Start("K34"); Wait(49); Do("K35");
            Fact("到场"); To("1037-10-16");
        }
        return list;
    }
}
