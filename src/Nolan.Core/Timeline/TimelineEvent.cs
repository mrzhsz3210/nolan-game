namespace Nolan.Core.Timeline;

/// <summary>
/// 一次预约。InstanceId 在一条时间线内唯一，区分大小写，已发出的 ID 也不能复用。
/// DueMinute 是从统一起点算起的分钟数，Order 是同一分钟内显式指定的先后序号。
/// </summary>
public sealed record TimelineEvent(string InstanceId, long DueMinute, int Order, bool RequiresChoice = false);
