using System.Collections.Immutable;
using Nolan.Content.Examples;
using Nolan.Core.Decisions;
using Nolan.Core.Operations;
using Nolan.Core.Statuses;
using static Nolan.Content.Examples.GranaryExample;

namespace Nolan.Game.Client;

internal enum Entry { City, Overview }

/// <summary>一次刷新只取角色可见的信息。LastAnswer 是本人操作成功后的回执。</summary>
internal sealed record GranaryView(long Minute, DecisionView? Work, DecisionView? Inspection,
    AccountView? Politics, AccountView? Allocation, AccountView? Treasury, AccountView? CityFunds,
    AccountView? Transport, ImmutableArray<StatusEffect> Traits, OperationQuestion? Question, string? LastAnswer)
{
    public bool Has(string status) => Traits.Any(trait => trait.StatusId == status);
    public long? Target => Work?.Active?.DueAt ?? Work?.CooldownUntil;
}

/// <summary>只有这里装配示例和推进模拟。查询、受理及答复均经过玩家接口。</summary>
internal sealed class GranaryClient
{
    private readonly OperationSession _simulation = new(Scenario, DemoSeed);
    private IPlayerOperations Player => _simulation;
    private readonly PlaybackClock _clock = new(Day);
    private int _requests;
    private string? _receipt;

    public GranaryView View { get; private set; }
    public bool Running => _clock.Running;
    public int Speed => _clock.Speed;
    public DecisionBlock Result { get; private set; }

    public GranaryClient() => View = Read();

    private GranaryView Read() => new(Player.CurrentMinute, Player.Query(Project), Player.Query(FollowUp),
        Player.Account(Points), Player.Account(Budget), Player.Account(Cash), Player.Account(Local),
        Player.Account(Freight), Player.Statuses(GranaryExample.City), Player.Pending, _receipt);

    public void SelectSpeed(int speed) => _clock.Select(speed);
    public void Pause() => _clock.Pause();

    public void Play()
    {
        if (Player.Pending is null)
            _clock.Play();
    }

    public DecisionBlock Start(Entry entry)
    {
        var key = entry == Entry.City ? new DecisionKey(Expansion, GranaryExample.City) : Project;
        Result = Player.Start(key, NextId());
        if (Result == DecisionBlock.None)
            _receipt = null;
        View = Read();
        return Result;
    }

    public DecisionBlock Inspect()
    {
        Result = Player.Start(FollowUp, NextId());
        View = Read();
        return Result;
    }

    private string NextId() => ++_requests == 1 ? FirstRequest : $"request-{_requests}";

    public DecisionBlock Answer(OperationQuestion question, string option)
    {
        Result = Player.Answer(question.InstanceId, question.StageId, option);
        if (Result == DecisionBlock.None)
            _receipt = option;
        View = Read();
        return Result;
    }

    public bool Tick(double delta)
    {
        var step = _clock.TakeMinutes(delta);
        if (step == 0)
            return false;
        var next = View.Minute + step;
        Advance(View.Target is long boundary ? Math.Min(boundary, next) : next);
        return true;
    }

    public void FastForward()
    {
        Pause();
        if (View.Target is long target)
            Advance(target);
    }

    private void Advance(long to)
    {
        var boundary = View.Target;
        Result = _simulation.AdvanceTo(to);
        View = Read();
        if (View.Question is not null || Result != DecisionBlock.None || View.Minute == boundary)
            Pause();
    }
}
