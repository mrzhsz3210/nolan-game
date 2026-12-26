// Smoke check only. The simulation and content are not implemented yet.
using System.Reflection;
using System.Runtime.InteropServices;

foreach (string name in new[] { "Nolan.Core", "Nolan.Content", "Nolan.Persistence" })
{
    var assembly = Assembly.Load(name);
    Console.WriteLine($"Loaded {assembly.GetName().Name}");
}
Console.WriteLine($"NOLAN_CONSOLE_OK | {RuntimeInformation.FrameworkDescription}");
