using System.Collections.Immutable;

namespace Nolan.Core.Statuses;

public enum ModifierKind { Flat, Rate, Factor }

/// <summary>Rate 是增减比例，Factor 是直接乘数。同阶段先平加、再合计比例、最后乘系数。</summary>
public readonly record struct Modifier(string MetricId, ModifierKind Kind, decimal Value, int Stage = 0)
{
    internal void Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(MetricId);
        ArgumentOutOfRangeException.ThrowIfNegative(Stage);
        if (!Enum.IsDefined(Kind))
            throw new ArgumentOutOfRangeException(nameof(Kind));
        if (Kind == ModifierKind.Factor)
            ArgumentOutOfRangeException.ThrowIfNegative(Value);
    }
}

public readonly record struct ModifierContribution(
    string SourceId, Modifier Modifier, string? StatusId = null, string? TargetId = null)
{
    internal void Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(SourceId);
        if (StatusId != null)
            ArgumentException.ThrowIfNullOrWhiteSpace(StatusId);
        if (TargetId != null)
            ArgumentException.ThrowIfNullOrWhiteSpace(TargetId);
        Modifier.Validate();
    }
}

public readonly record struct ModifierStep(
    int Stage, decimal Input, decimal Flat, decimal Rate, decimal Factor, decimal Output);

public sealed record ModifierResult(
    string MetricId, decimal BaseValue, ImmutableArray<ModifierContribution> Contributions,
    ImmutableArray<ModifierStep> Stages, decimal UnclampedValue, decimal Value);

public static class ModifierCalculator
{
    /// <summary>选出指定指标的来源。按 Stage 升序连续计算，最后才应用调用方给出的上下限。</summary>
    public static ModifierResult Calculate(string metricId, decimal baseValue,
        IEnumerable<ModifierContribution> contributions, decimal? minimum = null, decimal? maximum = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(metricId);
        ArgumentNullException.ThrowIfNull(contributions);
        if (minimum > maximum)
            throw new ArgumentException("Minimum exceeds maximum.", nameof(minimum));

        // 固定运算次序，避免来源枚举顺序影响 decimal 乘算和溢出检查。
        var entries = contributions.Where(entry =>
        {
            entry.Validate();
            return entry.Modifier.MetricId == metricId;
        })
            .OrderBy(x => x.Modifier.Stage)
            .ThenBy(x => x.Modifier.Kind)
            .ThenBy(x => x.TargetId, StringComparer.Ordinal)
            .ThenBy(x => x.StatusId, StringComparer.Ordinal)
            .ThenBy(x => x.SourceId, StringComparer.Ordinal)
            .ThenBy(x => x.Modifier.Value)
            .ToImmutableArray();

        var steps = ImmutableArray.CreateBuilder<ModifierStep>();
        decimal value = baseValue;
        foreach (var stage in entries.GroupBy(x => x.Modifier.Stage))
        {
            decimal flat = 0, rate = 0, factor = 1;
            foreach (var entry in stage)
            {
                var modifier = entry.Modifier;
                switch (modifier.Kind)
                {
                    case ModifierKind.Flat: flat += modifier.Value; break;
                    case ModifierKind.Rate: rate += modifier.Value; break;
                    case ModifierKind.Factor: factor *= modifier.Value; break;
                }
            }
            decimal input = value;
            value = (input + flat) * (1 + rate) * factor;
            steps.Add(new ModifierStep(stage.Key, input, flat, rate, factor, value));
        }

        return new ModifierResult(metricId, baseValue, entries, steps.ToImmutable(), value,
            Math.Clamp(value, minimum ?? decimal.MinValue, maximum ?? decimal.MaxValue));
    }
}
