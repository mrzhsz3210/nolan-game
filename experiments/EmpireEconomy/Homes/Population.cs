namespace Nolan.EmpireEconomy;

public sealed partial class HomesModule
{
    private const int MovingFamily = 2; // 试设一名求职者带一名随迁家属。

    private static int Staff(Town c) => c.Firms.Sum(f => f.Jobs);
    private static int Vacant(Firm f) => Math.Max(0, f.JobsWanted - f.Jobs);
    private static int Beds(Book b, Town c) => Math.Max(0, (int)b.Get(Key(c.Id) + "housing") - c.Residents);
    private static bool General(Firm f) => f.K is <= 6 or 8 or 9 or 10 or 12;
    private static int Opportunities(Town c) => c.Firms.Where(General).Sum(Vacant);

    private static void ObserveWork(Book b, Town c)
    {
        // 第 27 章以临工 24 个班为基准。不能用临工阈值把照薪休假者也算作缺工。
        // 持证者按本行业实际施术天数和疲劳折算负荷，单列观察，不增加就业人数。
        string city = Key(c.Id);
        int reduced = 0, longTerm = 0, overloaded = 0;
        foreach (var f in c.Firms)
        {
            string key = city + $"short{f.K}";
            decimal days = f.JobDays / Math.Max(1, f.Jobs);
            int temp = (int)decimal.Round(f.Jobs * f.TempShare);
            int low = days < 12 ? temp : 0;
            int persistent = Math.Min(low, (int)b.Get(key));
            if (days < 22) reduced += temp - persistent;
            longTerm += persistent;
            b.Set(key, low);
            decimal burden = f.MagicDays * (1 + .50m * f.Fatigue);
            if (days > 26) overloaded += f.Jobs;
            else if (f.Licensed > 0 && burden > 26 * f.Licensed) overloaded += f.Licensed;
        }
        b.Set(city + "reduced", reduced);
        b.Set(city + "longLack", longTerm);
        b.Set(city + "overload", overloaded);
    }
    private static int Applicants(Town c) => Math.Max(0, Math.Min(c.Jobless,
        Math.Min(c.Residents / 100 / MovingFamily, c.Residents - c.Jobless - Staff(c))));

    // 月末人手按已结工日和下期岗位调整。连续两个月工班不足才加快，
    // 不把季节性农闲、罢工当作连续滞销。专业名册由调用方留在原行业。
    private static int ReleaseCount(Book b, Firm f, int keep)
    {
        string key = $"Homes.{f.C}.spare.{f.K}";
        bool slack = f.K != 0 && f.Stop == 0 && f.JobDays < 12m * f.Jobs && keep < f.Jobs * .70m;
        bool persistent = slack && b.Get(key) == b.Month - 1 && b.Month > 1;
        if (slack) b.Set(key, b.Month);
        else b.Extra.Remove(key);
        if (keep >= f.Jobs) return 0;
        int pace = Math.Max(1, f.Jobs / 100);
        if (persistent) pace = Math.Max(pace, Math.Min(f.Jobs / 20, (f.Jobs - keep) / 8));
        return Math.Min(f.Jobs - keep, pace);
    }

    private static void Move(Book b)
    {
        int residents = b.Cities.Sum(c => c.Residents);
        int persons = b.Cities.Sum(c => Staff(c) + c.Jobless);
        int certificates = b.Cities.Sum(c => c.Firms.Sum(f => f.Licensed));

        // 上期在途登记仍属原城求职者，季末重新确认房源和空缺后才迁出、迁入并就职。
        // 到达前不占用目标城的新工资，也不把同一个人计入两地。
        if (b.Month % 3 == 0)
            foreach (var source in b.Cities)
                Arrive(b, source);

        foreach (var town in b.Cities)
        {
            int hired = 0, released = 0;
            foreach (var f in town.Firms)
            {
                int keep = Math.Max(f.JobsWanted, f.Licensed + f.Trainees);
                int n = ReleaseCount(b, f, keep);
                if (n == 0) continue;
                f.Jobs -= n;
                town.Jobless += n;
                released += n;
            }
            // 本地换岗不迁户，绝不据此增加持证人数。专业部门只接收慢速补充的普通辅助岗位。
            foreach (var f in town.Firms.OrderByDescending(f => f.BaseWage))
            {
                if (town.Jobless == 0) break;
                if (f.BaseJobs <= 0 || Vacant(f) == 0) continue;
                int pace = Math.Max(1, f.BaseJobs / (General(f) ? 80 : 240));
                int n = Math.Min(Math.Min(pace, town.Jobless), Vacant(f));
                f.Jobs += n;
                town.Jobless -= n;
                hired += n;
            }
            string prefix = Key(town.Id);
            b.Set(prefix + "localHires", hired);
            b.Set(prefix + "released", released);
            b.Set(prefix + "vacant", Opportunities(town));
            b.Set(prefix + "beds", Beds(b, town));
            Ensure(town.Jobless >= 0 && Staff(town) + town.Jobless <= town.Residents &&
                town.MovedOut <= (town.Residents + town.MovedOut - town.MovedIn) / 100, "迁居人数越界");
        }
        if (b.Month % 3 == 2) PlanMoves(b);
        Ensure(b.Cities.Sum(c => c.Residents) == residents &&
            b.Cities.Sum(c => Staff(c) + c.Jobless) == persons &&
            b.Cities.Sum(c => c.Firms.Sum(f => f.Licensed)) == certificates &&
            b.Cities.Sum(c => c.MovedIn - c.MovedOut) == 0, "人口、劳力或持证者不守恒");
    }

    private static decimal Route(Book b, Town from, Town to) =>
        b.Target(from.Id) || b.Target(to.Id) ? b.Policy.Freight : 1m;

    private static void PlanMoves(Book b)
    {
        var room = b.Cities.Select(c => Math.Min(Opportunities(c), Beds(b, c) / MovingFamily)).ToArray();
        // 先按最近实际购买力差和交通机会择地，再同时占用待确认的岗位和床位。
        foreach (var from in b.Cities.OrderBy(c => b.Get(Key(c.Id) + "real")).ThenBy(c => c.Id))
        {
            string key = Key(from.Id);
            decimal origin = b.Get(key + "real");
            int slots = Applicants(from);
            if (slots == 0) continue;
            int best = -1;
            decimal gain = 0;
            foreach (var to in b.Cities)
            {
                if (to.Id == from.Id || room[to.Id] == 0) continue;
                decimal route = Route(b, from, to);
                decimal advantage = (b.Get(Key(to.Id) + "real") - origin - .01m) * route;
                if (advantage <= gain) continue;
                gain = advantage;
                best = to.Id;
            }
            if (best < 0) continue;
            int moves = (int)decimal.Floor(Math.Min(slots, room[best]) * Route(b, from, b.Cities[best]));
            if (moves <= 0) continue;
            b.Set(key + "to", best);
            b.Set(key + "moving", moves * MovingFamily);
            room[best] -= moves;
        }
    }

    private static void Arrive(Book b, Town from)
    {
        string key = Key(from.Id);
        int pending = (int)b.Get(key + "moving");
        if (pending <= 0) return;
        var to = b.Cities[(int)b.Get(key + "to")];
        b.Set(key + "moving", 0);
        b.Set(key + "to", -1);
        int incoming = pending / MovingFamily;
        int assign = Math.Min(Applicants(from), Math.Min(Opportunities(to), Beds(b, to) / MovingFamily));
        if (b.Get(Key(to.Id) + "real") <= b.Get(key + "real") + .01m) return;
        int workers = Math.Min(assign, Math.Min(incoming, (int)decimal.Floor(Applicants(from) * Route(b, from, to))));
        if (workers <= 0) return;
        int movers = workers * MovingFamily;
        decimal cash = R(b.Balance(Acct.Home(from.Id)) * movers / from.Residents);
        Transfer(b, from, to, cash);
        from.Jobless -= workers;
        from.Residents -= movers;
        from.MovedOut += movers;
        to.Residents += movers;
        to.MovedIn += movers;
        int left = workers;
        foreach (var f in to.Firms.Where(General).OrderByDescending(f => f.BaseWage))
        {
            int n = Math.Min(left, Vacant(f));
            f.Jobs += n;
            left -= n;
            if (left == 0) break;
        }
        Ensure(left == 0, "实际接收岗位不足");
    }

    private static void Transfer(Book b, Town from, Town to, decimal amount)
    {
        // 仅转移随迁者携带的现款。已存款的余额和原商铺债权仍在原属账簿。
        var parts = Divide(amount, Enumerable.Range(0, Groups)
            .Select(i => b.Get(Key(from.Id) + $"g{i}.cash")).ToArray());
        decimal moved = b.Pay(Acct.Home(from.Id), Acct.Home(to.Id), amount, "迁居家庭携款");
        Ensure(moved == amount, "迁居携款不足");
        for (int i = 0; i < Groups; i++)
        {
            string debit = Key(from.Id) + $"g{i}.cash";
            string credit = Key(to.Id) + $"g{i}.cash";
            b.Set(debit, b.Get(debit) - parts[i]);
            b.Set(credit, b.Get(credit) + parts[i]);
        }
    }
}
