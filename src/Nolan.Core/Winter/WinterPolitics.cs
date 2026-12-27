using Nolan.Core.Winter.Politics;
namespace Nolan.Core.Winter;

public sealed partial class WinterSession
{
    public CabinetRoll[] Ballots()
    {
        var c=Active??_save.Finished.FirstOrDefault(x=>x.Role==Role.Oswin);
        if(c is not {Role:Role.Oswin})return [];
        var f=Facts(c);
        return f.Franchise.Ballots.Concat(f.Crown.Ballots).OrderBy(r=>r.Day).ToArray();
    }

    public CityPoliticalView[] LocalOpinion(Role viewer, string poll="")
    {
        if(viewer>=Role.Celestin || Active!=null && viewer!=Active.Role)return [];
        var c=Active??_save.Finished.FirstOrDefault(x=>x.Role==viewer);
        if(c==null)return [];
        var f=Facts(c);
        var cities=WinterCabinet.CityPolitics(f.Today,f["visit"],f["print"],f["network"],f["release"],
            f["argument"],viewer.ToString(),poll,WinterReading.Received(f)==null?"":f["chalk"]);
        if (!cities.Select(x=>x.Name).SequenceEqual(f.Market.Cities.Select(x=>x.Name)))
            throw new InvalidOperationException("城市名册顺序不一致。");
        return cities;
    }
}
