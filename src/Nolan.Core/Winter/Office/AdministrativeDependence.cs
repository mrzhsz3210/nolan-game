using System.Collections.Immutable;

namespace Nolan.Core.Winter.Office;

/// <summary>
/// 分工按月写入相应的部或专项，剧情即时变化直接入账。试算收权时取尚在办理的最高一项。
/// 这里不保存三方信任、槽位或办事效率。
/// </summary>
public sealed class AdministrativeDependence
{
    private sealed record Project(Ministry Owner, int Value, bool Active);
    private sealed record Entry(int Month, Ministry Owner, string? Project, int Change);
    private ImmutableDictionary<Ministry, int> _values = Enum.GetValues<Ministry>()
        .Where(m => m != Ministry.Works).ToImmutableDictionary(m => m, _ => 0);
    private ImmutableDictionary<string, Project> _projects = ImmutableDictionary<string, Project>.Empty;
    private ImmutableHashSet<string> _actions = [];
    private ImmutableArray<Entry> _deferred = [];
    private int _through = -1;

    internal AdministrativeDependence Fork() => (AdministrativeDependence)MemberwiseClone();
    internal void FoundWorks() => _values = _values.Add(Ministry.Works, 0);
    public int? Department(Ministry owner) => _values.TryGetValue(owner, out int value) ? value : null;
    public int? Assignment(string id) => _projects.GetValueOrDefault(id)?.Value;
    public bool Ongoing(string id) => _projects.GetValueOrDefault(id)?.Active == true;
    public int Overall => Math.Max(_values.Values.Max(),
        _projects.Values.Where(p => p.Active).Select(p => p.Value).DefaultIfEmpty().Max());

    public bool Open(string id, Ministry owner)
    {
        if (string.IsNullOrWhiteSpace(id) || _projects.ContainsKey(id) || !_values.ContainsKey(owner)) return false;
        _projects = _projects.Add(id, new(owner, 0, true));
        return true;
    }

    public bool Finish(string id)
    {
        if (!_projects.TryGetValue(id, out var project) || !project.Active) return false;
        _projects = _projects.SetItem(id, project with { Active = false });
        return true;
    }

    public bool Accepts(string id, int month, Ministry owner, string? project) =>
        !string.IsNullOrWhiteSpace(id) && !_actions.Contains(id) && month > _through && _values.ContainsKey(owner) &&
        (project == null || _projects.TryGetValue(project, out var item) && item.Owner == owner && item.Active);

    public bool Record(string id, int month, Ministry owner, bool personal, bool immediate = false,
        string? project = null)
    {
        if (!Accepts(id, month, owner, project)) return false;
        _actions = _actions.Add(id);
        var work = new Entry(month, owner, project, personal ? 3 : -2);
        if (immediate) Apply(work);
        else _deferred = _deferred.Add(work);
        return true;
    }

    public bool MonthEnd(int month)
    {
        if (month <= _through) return false;
        foreach (var work in _deferred.Where(e => e.Month <= month).OrderBy(e => e.Month)) Apply(work);
        _deferred = _deferred.Where(e => e.Month > month).ToImmutableArray();
        _through = month;
        return true;
    }

    private void Apply(Entry work)
    {
        int Update(int value) => Math.Clamp(value + work.Change, 0, 100);
        if (work.Project is { } id)
        {
            var prior = _projects[id];
            _projects = _projects.SetItem(id, prior with { Value = Update(prior.Value) });
        }
        else _values = _values.SetItem(work.Owner, Update(_values[work.Owner]));
    }
}
