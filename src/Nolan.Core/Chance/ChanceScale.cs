namespace Nolan.Core.Chance;

/// <summary>每档含下限。文字由内容层提供，档位不参与判定。</summary>
public readonly record struct ChanceBand(decimal MinimumPercent, string Text);

/// <summary>仅把此预览交给玩家界面。</summary>
public sealed record ChancePreview(string Text);

/// <summary>纯文字预览，不访问随机种子或判定记录。</summary>
public sealed class ChanceScale
{
    private readonly ChanceBand[] _bands;

    public ChanceScale(IEnumerable<ChanceBand> bands)
    {
        ArgumentNullException.ThrowIfNull(bands);
        _bands = bands.ToArray();
        if (_bands.Length == 0 || _bands[0].MinimumPercent != 0m)
            throw new ArgumentException("The first band must start at zero.", nameof(bands));

        for (int i = 0; i < _bands.Length; i++)
        {
            var band = _bands[i];
            ArgumentException.ThrowIfNullOrWhiteSpace(band.Text);
            if (band.MinimumPercent > 100m || (i > 0 && band.MinimumPercent <= _bands[i - 1].MinimumPercent))
                throw new ArgumentException("Band thresholds must increase up to at most 100.", nameof(bands));
        }
    }

    public ChancePreview Preview(decimal successPercent)
    {
        ChanceRoll.ValidatePercent(successPercent);
        return new ChancePreview(_bands.Last(band => band.MinimumPercent <= successPercent).Text);
    }
}
