using System.Reflection;
using System.Runtime.InteropServices;

if (args is ["--demo" or "--granary"])
{
    Console.OutputEncoding = System.Text.Encoding.UTF8;
    if (args[0] == "--demo")
    {
        Demo.Run();
        Console.WriteLine();
    }
    GranaryDemo.Run();
    return;
}

foreach (string name in new[] { "Nolan.Core", "Nolan.Content", "Nolan.Persistence" })
{
    var assembly = Assembly.Load(name);
    Console.WriteLine($"Loaded {assembly.GetName().Name}");
}
Console.WriteLine($"NOLAN_CONSOLE_OK | {RuntimeInformation.FrameworkDescription}");
