namespace Nolan.Game.Client;

/// <summary>只累积尚未交给模拟端的帧间隔。暂停和快进时丢弃余量，不保存世界时间。</summary>
internal sealed class PlaybackClock(double minutesPerSecond)
{
    public static ReadOnlySpan<int> Speeds => [1, 4, 12];
    public int Speed { get; private set; } = 1;
    public bool Running { get; private set; }
    private double _seconds;

    public void Select(int speed)
    {
        if (!Speeds.Contains(speed))
            throw new ArgumentOutOfRangeException(nameof(speed));
        Speed = speed;
    }

    public void Play() => Running = true;

    public void Pause()
    {
        Running = false;
        _seconds = 0;
    }

    public long TakeMinutes(double delta)
    {
        if (!Running)
            return 0;

        // 合并帧，避免高刷新率下反复结算及查询完全相同的界面。
        _seconds += delta;
        if (_seconds < 0.1)
            return 0;
        var minutes = (long)(_seconds * minutesPerSecond * Speed);
        _seconds -= minutes / (minutesPerSecond * Speed);
        return minutes;
    }
}
