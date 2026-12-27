using System.Text.Json;
using System.Collections.Immutable;

namespace Nolan.Content.Winter;

public sealed record WinterTopic(int Number,string Title,string Scope,string Place,string Task,string Proof,string Target,int Row);

/// <summary>在独立的试验目录中按专题定位。此处不读取玩家持有的卷宗。</summary>
public static class WinterCatalogue
{
    public static readonly ImmutableArray<WinterTopic> All=Load();
    private static ImmutableArray<WinterTopic> Load()
    {
        using var file=typeof(WinterCatalogue).Assembly.GetManifestResourceStream("Winter.Index.json")
            ?? throw new InvalidDataException("缺少试验目录。");
        var entries=JsonSerializer.Deserialize<ImmutableArray<WinterTopic>>(file);
        if(entries.IsDefaultOrEmpty || entries.Length<51 ||
            !entries.Select(t=>t.Number).SequenceEqual(Enumerable.Range(0,entries.Length)) ||
            entries.Any(t=>t.Target==null || t.Row<0 || new[]{t.Title,t.Scope,t.Place,t.Task,t.Proof}.Any(string.IsNullOrWhiteSpace)))
            throw new InvalidDataException("试验目录有缺页。");
        return entries;
    }
}
