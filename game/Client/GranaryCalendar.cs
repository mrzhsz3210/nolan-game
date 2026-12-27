using static Nolan.Content.Examples.GranaryExample;

namespace Nolan.Game.Client;

/// <summary>只供试玩显示。沿用开局试排的 1028 年元旦，不参与模拟计时与月结。</summary>
internal readonly record struct GranaryCalendar(DateOnly Date, double MonthProgress)
{
    public string Month => $"{Date.Year} 年 {Date.Month} 月";
    public string DocumentDate => $"{Month} {Date.Day} 日";

    public static GranaryCalendar At(long minute)
    {
        var date = new DateOnly(1028, 1, 1).AddDays((int)(minute / Day));
        var elapsed = (date.Day - 1) * Day + minute % Day;
        return new(date, (double)elapsed / (DateTime.DaysInMonth(date.Year, date.Month) * Day));
    }
}
