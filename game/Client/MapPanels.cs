namespace Nolan.Game.Client;

internal enum Page { Region, City, Overview, Finance, Works, Transport, Archive }

/// <summary>地图上的左右两栏与独占专题。只记录导航，不持有经济、决议或时间状态。</summary>
internal sealed class MapPanels
{
    public Page Left { get; private set; }
    public bool City { get; private set; }
    public bool Archive { get; private set; }
    private bool _cityLast;

    public Page Front => Archive ? Page.Archive : City && (_cityLast || Left == Page.Region) ? Page.City : Left;

    public IEnumerable<string> Tabs()
    {
        if (Archive)
        {
            yield return nameof(Page.Archive);
            yield break;
        }
        if (Left != Page.Region || !City)
            yield return Left.ToString();
        if (City)
            yield return nameof(Page.City);
    }

    public void Select(Page page, bool toggle = true)
    {
        if (page == Page.Archive)
        {
            Archive = !toggle || !Archive;
            return;
        }
        var wasCovered = Archive;
        Archive = false;
        if (page == Page.Region)
        {
            Left = Page.Region;
            City = false;
        }
        else if (page == Page.City)
        {
            City = !toggle || wasCovered || !City;
            _cityLast = City;
        }
        else
        {
            Left = toggle && !wasCovered && Left == page ? Page.Region : page;
            _cityLast = false;
        }
    }
}
