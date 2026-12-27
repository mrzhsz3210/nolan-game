using System.Globalization;
using Nolan.Core.Decisions;
using Nolan.Core.Statuses;
using Nolan.Game.Client;
using static Nolan.Content.Examples.GranaryExample;

namespace Nolan.Game.Granary;

internal static class GranaryText
{
    public static string Number(decimal? value) => value?.ToString("#,0.##", CultureInfo.InvariantCulture) ?? "未知";
    public static string Date(long minute) => GranaryCalendar.At(minute).DocumentDate;
    public static string Duration(long minutes) => $"{minutes / Day} 日";

    public static string Trait(string id) => id switch
    {
        Restricted => "仓场施工限行",
        Expanded => "粮仓扩建完工",
        _ => "城市特质"
    };

    public static string Effect(StatusEffect trait)
    {
        var modifier = trait.Modifiers.FirstOrDefault(x => x.Modifier.MetricId == Freight).Modifier;
        if (modifier.MetricId != Freight)
            return "";
        var n = modifier.Value;
        return modifier.Kind switch
        {
            ModifierKind.Rate => n.ToString("+0.##%;-0.##%;0%", CultureInfo.InvariantCulture),
            ModifierKind.Flat => n.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture),
            _ => $"×{Number(n)}"
        };
    }

    public static string Choice(string option) => option switch
    {
        Reroute => "安排车队绕行",
        Stagger => "分时放行车队",
        _ => "答复"
    };

    public static string Receipt(string? answer) => answer switch
    {
        Reroute => "已下达绕行令",
        Stagger => "已下达分时放行令",
        _ => ""
    };

    public static string Block(DecisionView? view) => view?.Block switch
    {
        DecisionBlock.None => "",
        DecisionBlock.InProgress => "已受理，办理期间不能撤销或重复申请。",
        DecisionBlock.Waiting => "请先答复待处理的事件。",
        DecisionBlock.CoolingDown when view.CooldownUntil is long until =>
            $"冷却中，{Date(until)} 可再次申请。",
        DecisionBlock.AlreadyFinished => "此项决议已办结。",
        DecisionBlock.Conditions => view.PublicReasonKey switch
        {
            Points => "政治点数不足。",
            Budget => "中央预算额度不足。",
            Cash => "国库现金不足。",
            Local => "白榆地方款不足。",
            _ => "尚未满足办理条件。"
        },
        DecisionBlock.AtCapacity => "已达到同时办理的上限。",
        _ => "当前不可办理。"
    };

    public static string Guide(GranaryView view, Page page, bool running)
    {
        if (view.Question != null)
            return "重大事件已截停时间，请选择调度方式。";
        if (page is Page.Finance or Page.Transport or Page.Archive || page == Page.Region && view.Work?.Active != null)
            return view.Work?.Active != null
                ? "从「建设」查看工期或快进至完工。切换页面不会中断施工。"
                : "从「决议」查看白榆当前可以办理的事项。";
        if (view.Work?.Active != null)
            return running ? "施工中。按空格暂停，或快进至下一次需要你处理的事项。"
                : "按空格继续，或快进至完工。有重大事件时会自动暂停。";
        if (view.Inspection?.Block == DecisionBlock.None)
            return "仓场已完工。可从「城市」或「决议」办理「检查白榆粮仓」。";
        if (view.Inspection?.Block == DecisionBlock.AlreadyFinished)
            return "检查已办结。本轮试玩完成，可重新试玩，体验另一种调度方式。";
        return page == Page.Region ? "点击地图上的「白榆」，或从顶栏「决议」办理仓场扩建。"
            : "核对拨款与工期，点击「批准扩建」开工。";
    }
}
