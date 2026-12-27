using Nolan.Core.Assembly;
using static Nolan.Core.Winter.Politics.WinterPoliticsData;

namespace Nolan.Core.Winter.Politics;

public static partial class ElmHearing
{
    private const string Lange = "grete-lange";
    private const string DorlinSeat = "seat-06";

    // 直接使用八区既有席位。本次推演只指定听证所需的当届登记，不写回 1028 年原册。
    private sealed record Bench(AssemblyRoster Roster, AssemblyAttendance Attendance, string? Abstainer);

    private static Bench Convene(string scenario)
    {
        var seated = Opening.Roster.Register([new(DorlinSeat, Lange)]);
        string? absent = null, abstain = null;
        switch (scenario)
        {
            case "full":
                break;
            case "absent":
                // 朗格已经离任，铎林原有代表重新登记。另有一席缺席，一名到会者弃权。
                seated = seated.Register([new(DorlinSeat, Opening.Roster.Seats[DorlinSeat].MemberId!)]);
                absent = "member-30";
                abstain = "member-22";
                break;
            case "vacant":
                seated = seated.RemoveMember(Lange);
                abstain = "member-22";
                break;
            case "retired":
                seated = seated.RemoveMember("member-45");
                abstain = "member-30";
                break;
            case "mixed":
                seated = seated.RemoveMember(Lange).RemoveMember("member-45");
                break;
            case "away":
                absent = Lange;
                abstain = "member-22";
                break;
            default:
                throw new ArgumentException("未知听证名册。", nameof(scenario));
        }
        var present = seated.Seats.Values.Select(s => s.MemberId).OfType<string>().Where(id => id != absent);
        var attendance = seated.CheckAttendance(present);
        if (!attendance.HasQuorum(AssemblyMatter.Ordinary) ||
            abstain != null && !attendance.MemberIds.Contains(abstain))
            throw new InvalidOperationException("听证出席或弃权记录不符。");
        return new(seated, attendance, abstain);
    }

    /// <summary>供独立验收核对法定人数、重复签到、离任者与空缺。不能据此修改既成听证。</summary>
    public static AssemblyAttendance CheckAttendance(string roster, IEnumerable<string> memberIds) =>
        Convene(roster).Roster.CheckAttendance(memberIds);

    private static ElmHearingSeat[] Roll(Bench bench, bool reveal)
    {
        var seats = new ElmHearingSeat[Opening.Roster.StatutorySeatCount];
        // 逐席列出仍有效的选区、缺席者及注销痕迹。空缺和已注销记录上不放前任的身份。
        int index = 0;
        foreach (var original in Opening.Roster.Seats.Values.OrderBy(s => s.SeatId, StringComparer.Ordinal))
        {
            var profile = CabinetJournal.SeatProfile(index + 1);
            bool exists = bench.Roster.Seats.TryGetValue(original.SeatId, out var seat);
            string id = seat.MemberId ?? "";
            bool present = bench.Attendance.MemberIds.Contains(id);
            string status = !exists ? "注销" : id == "" ? "空缺" : !present ? "缺席" : "在席";
            string name = id == "" ? "" : id == Lange ? "格蕾特·朗格" : profile.Name;
            string party = id == "" ? "" : profile.Party;
            seats[index++] = new(profile.Number, id, name, party, profile.District, profile.Kind, status, "", false);
        }
        if (!reveal) return seats;

        // 专案以最初表态为起点。核账、自由派、劳工及一名独立议员支持议会续查。
        // 交卷与另提赔偿的书面条件使一位在席的铎林代表改投法院，未到会者不能代投。
        var candidates = new[] { Lange, "member-06", "member-08" };
        var dorlin = Districts.Single(d => d.Id == "dorlin");
        string switcher = candidates.First(id => bench.Attendance.MemberIds.Contains(id)
            && id != bench.Abstainer && dorlin.Seats.Any(key => bench.Roster.Seats[key].MemberId == id)
            && InitiallyHouse(id));
        for (int i = 0; i < seats.Length; i++)
        {
            var entry = seats[i];
            if (!bench.Attendance.MemberIds.Contains(entry.MemberId)) continue;
            bool changed = entry.MemberId == switcher;
            string vote = entry.MemberId == bench.Abstainer ? "弃权" :
                !changed && InitiallyHouse(entry.MemberId) ? "议会" : "法院";
            seats[i] = entry with { Vote = vote, Changed = changed };
        }
        if (seats.Count(s => s.Vote != "") != bench.Attendance.PresentCount ||
            seats.Count(s => s.Changed) != 1 || seats.All(s => s.Vote != "法院") ||
            seats.Count(s => s.Vote == "法院") != seats.Count(s => s.Vote == "议会"))
            throw new InvalidOperationException("本案须按实际出席唱出两案有效票相等。");
        return seats;

        static bool InitiallyHouse(string id) => id is Lange or "member-30" ||
            Opening.Deputies[id].Party is Reform or "liberal" or Labor;
    }
}
