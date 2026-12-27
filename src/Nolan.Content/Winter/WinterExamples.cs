using System.Text.Json;
using System.Collections.Immutable;
using Nolan.Core.Winter;

namespace Nolan.Content.Winter;

public static class WinterExamples
{
    public static readonly ImmutableArray<WinterScript> All=Load();
    private static ImmutableArray<WinterScript> Load()
    {
        using var file=typeof(WinterExamples).Assembly.GetManifestResourceStream("Winter.Examples.json")
            ?? throw new InvalidDataException("缺少收讫簿试验单。");
        var choices=JsonSerializer.Deserialize<ImmutableArray<WinterScript>>(file);
        if(choices.IsDefaultOrEmpty || choices.Length!=20 || choices[0].Picks.Count!=0 ||
            choices.Select(s=>s.Name).Distinct().Count()!=choices.Length ||
            choices.Any(t=>t.Picks==null || string.IsNullOrWhiteSpace(t.Name) || t.Name.Length>24))
            throw new InvalidDataException("收讫簿试验单不全。");
        return choices;
    }
}
