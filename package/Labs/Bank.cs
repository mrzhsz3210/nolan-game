using Nolan.EmpireEconomy;

namespace Nolan.Practice;

// 练习二。新贷款使用当月的报价，旧约先按签约时的利率清算。
internal static class Bank
{
    public static void Run(int basisPoints)
    {
        var normal = Presets.All["base"];
        var policy = normal with { RateBps = basisPoints };
        Presets.Validate(policy);
        Console.WriteLine($"\n02  调息  ·  乙局相对甲局调整 {basisPoints} 基点");
        var a = new NationalEngine(normal);
        var b = new NationalEngine(policy);
        int end = policy.Start + policy.Duration;
        for (int month = 1; month <= end; month++)
        {
            var x = a.Advance(month).State;
            var y = b.Advance(month).State;
            var expected = month >= policy.Start && month < end ? basisPoints / 10000m : 0m;
            if (y.Rate - x.Rate != expected || month <= policy.Start && x.BankInterest != y.BankInterest)
                throw new InvalidDataException($"第 {month} 期的报价窗口或旧约付息错误");
            if (month == policy.Start && basisPoints == 250 && x.LoanFlow == y.LoanFlow)
                throw new InvalidDataException("样本未重现实放差异");
            if (month == policy.Start - 1 || month == policy.Start || month == policy.Start + 1 || month == end)
                Console.WriteLine($"第 {month} 期  年率 {x.Rate:P2} / {y.Rate:P2}  实放 {x.LoanFlow:N2} / {y.LoanFlow:N2}  实收企业息 {x.BankInterest:N2} / {y.BankInterest:N2}");
        }
        Console.WriteLine("最后一行已恢复日常报价，仍在履行的合同继续结算。");
    }
}
