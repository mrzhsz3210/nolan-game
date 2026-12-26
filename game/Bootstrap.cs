using System.Reflection;
using Godot;

namespace Nolan.Game;

// This blank scene checks the managed runtime and export pipeline only.
public partial class Bootstrap : Node
{
    public override void _Ready()
    {
        foreach (var name in new[] { "Nolan.Core", "Nolan.Content", "Nolan.Persistence" })
        {
            var assembly = Assembly.Load(name);
            GD.Print($"Loaded {assembly.GetName().Name}");
        }
        GD.Print("NOLAN_GODOT_OK | C# bootstrap only");
    }
}
