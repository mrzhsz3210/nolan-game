using System.Globalization;
using System.Text;
using Nolan.Practice;

Console.OutputEncoding = new UTF8Encoding(false);
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

try
{
    string lab = args.Length == 0 ? "all" : args[0];
    if (args.Length > 2 || (args.Length > 1 && lab is not ("magic" or "bank" or "save" or "ledger")))
        return Help(2);
    if (lab is "--help" or "-h") return Help(0);

    Console.WriteLine("诺岚经济实践  /  1028—1047  /  种子 1028");
    switch (lab)
    {
        case "all":
        case "--check":
            Magic.Run(1.45m);
            Bank.Run(250);
            Checkpoint.Run(lab == "all" ? 55 : 240);
            Ledger.Run(120);
            Console.WriteLine("PASS  四项实践通过。用 --help 查看可调参数。");
            break;
        case "magic": Magic.Run(args.Length == 1 ? 1.45m : decimal.Parse(args[1], NumberStyles.AllowDecimalPoint)); break;
        case "bank": Bank.Run(args.Length == 1 ? 250 : int.Parse(args[1])); break;
        case "save": Checkpoint.Run(args.Length == 1 ? 55 : int.Parse(args[1])); break;
        case "ledger": Ledger.Run(args.Length == 1 ? 120 : int.Parse(args[1])); break;
        default: return Help(2);
    }
    return 0;
}
catch (Exception e) when (e is ArgumentException or FormatException or OverflowException)
{
    Console.Error.WriteLine("参数不在范围内。小数请用点号，月份请用整数。");
    return Help(2);
}
catch (Exception e)
{
    Console.Error.WriteLine($"复核中断  {e.Message}");
    return 1;
}

static int Help(int code)
{
    Console.WriteLine("""
        dotnet run -c Release -- <实验名> [可选值]

        magic   1.45    机械扩单，乙局施术强度为 0.75 到 1.50 倍
        bank    250     政策利率相对此前调整 -200 到 500 个基点
        save    55      第 40 月保存，续算到第 41 到 240 月
        ledger  120     复核指定月份，范围为 1 到 240
        --check         运行四项，读档对照延长至第 240 月
        不带参数         运行四项，读档对照算到第 55 月
        """);
    return code;
}
