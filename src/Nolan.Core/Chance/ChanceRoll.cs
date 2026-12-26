using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Nolan.Core.Chance;

internal static class ChanceRoll
{
    // 一个百分点分成 10^28 份，覆盖 decimal 的全部小数位。
    private const decimal Scale = 1e28m;
    private static readonly UInt128 Range = 100 * (UInt128)Scale;
    private static readonly UInt128 Limit = UInt128.MaxValue - UInt128.MaxValue % Range;

    internal static void ValidatePercent(decimal successPercent)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(successPercent);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(successPercent, 100m);
    }

    internal static bool Succeeds(ulong seed, ChanceId id, decimal successPercent)
    {
        if (successPercent is 0m or 100m)
            return successPercent == 100m;

        // 分开换算，避免整个百分数乘以 Scale 时溢出 decimal。
        decimal whole = decimal.Truncate(successPercent);
        UInt128 threshold = (UInt128)whole * (UInt128)Scale + (UInt128)((successPercent - whole) * Scale);
        return Draw(seed, id) < threshold;
    }

    private static UInt128 Draw(ulong seed, ChanceId id)
    {
        // 每个判定独立取样，不依赖全局游标或进程内的字符串哈希。
        // 实例长度分隔两个 ID，即使它们含有分隔符也不会混淆。
        for (int attempt = 0; ; attempt++)
        {
            string key = FormattableString.Invariant($"{seed}/{attempt}/{id.InstanceId.Length}/{id.InstanceId}{id.StageId}");
            byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
            UInt128 sample = BinaryPrimitives.ReadUInt128BigEndian(hash);
            // 舍弃末尾不足一个完整区间的部分，避免取余偏差。
            if (sample < Limit)
                return sample % Range;
        }
    }
}
