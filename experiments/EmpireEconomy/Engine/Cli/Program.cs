using System.Globalization;
using System.Text;
using Nolan.EmpireEconomy;

CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
Console.OutputEncoding=new UTF8Encoding(false);
if(args.Length==0 || args[0]=="--help")
{
    Console.WriteLine("""
        --kernel | --check | --list
        --sample <preset> <1..240> [seed]
        --book <preset> <1..240> [seed]
        --export <preset> <1..240> <folder> [seed]
        --batch <folder> [months] [seed]
        --save <preset> <1..240> <checkpoint> [seed]
        --resume <checkpoint> <lastMonth> [updatedCheckpoint]
        """);
    return;
}
if(args is ["--kernel"]) { NationalChecks.Kernel();return; }
if(args is ["--check"]) { NationalChecks.Run();return; }
if(args is ["--list"]) {Console.WriteLine(NationalReports.Json(Presets.All));return;}
if(args[0]=="--batch" && args.Length is >=2 and <=4)
{
    NationalReports.Batch(args[1],args.Length>2?int.Parse(args[2]):240,args.Length>3?int.Parse(args[3]):1028);
    return;
}
if(args[0]=="--resume" && args.Length is 3 or 4)
{
    var engine=NationalEngine.Resume(File.ReadAllText(args[1]));
    int through=int.Parse(args[2]);
    foreach(var _ in engine.Through(through)) { }
    if(args.Length==4) File.WriteAllText(args[3],engine.Save());
    Console.WriteLine(NationalReports.Json(NationalReports.Frame(engine.Snapshot())));
    return;
}
if(args.Length>=3 && Presets.All.TryGetValue(args[1],out var plan))
{
    int months=int.Parse(args[2]);
    if(months is <1 or >240) throw new ArgumentOutOfRangeException(nameof(months));
    int seedOffset=args[0] is "--export" or "--save"?4:3;
    if(args.Length==seedOffset+1) plan=plan with {Seed=int.Parse(args[seedOffset])};
    else if(args.Length!=seedOffset) throw new ArgumentException("参数数量错误，请查看 --help。");
    if(args[0]=="--export") {NationalReports.Export(plan,months,args[3]);return;}
    if(args[0] is "--sample" or "--book" or "--save")
    {
        var engine=new NationalEngine(plan);
        Book b=engine.Through(months).Last();
        if(args[0]=="--save") File.WriteAllText(args[3],engine.Save());
        else Console.WriteLine(NationalReports.Json(args[0]=="--sample"?NationalReports.Frame(b):b));
        return;
    }
}
throw new ArgumentException("参数或方案名错误，请查看 --help 与 --list。");
