using System.Text.Json;
using System.Text.Json.Serialization;
using Nolan.Content.Examples;
using Nolan.Core.Winter;

namespace Nolan.Content.Winter;

public static class WinterLibrary
{
    public static WinterPack Load()
    {
        using var file = typeof(WinterLibrary).Assembly.GetManifestResourceStream("Winter.Elm.json")
            ?? throw new InvalidDataException("缺少白榆冬赈剧本。");
        var book = JsonSerializer.Deserialize<WinterBook>(file, new JsonSerializerOptions
        {
            Converters = { new JsonStringEnumConverter() },
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        }) ?? throw new InvalidDataException("冬赈剧本为空。");
        return new WinterPack(book, FinanceExample.Granary());
    }
}
