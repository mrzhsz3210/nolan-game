namespace Nolan.Core.Finance;

/// <summary>以洛朗输入，最小一赫勒。校验范围保证合计和差额能精确保留两位。</summary>
internal static class Money
{
    internal static bool Valid(decimal amount) =>
        amount >= 0 && amount <= long.MaxValue / 100m && decimal.Round(amount, 2) == amount;

    internal static decimal Require(decimal amount, string name) =>
        Valid(amount) ? amount : throw new ArgumentOutOfRangeException(name);
}
