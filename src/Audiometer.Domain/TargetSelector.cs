namespace Audiometer.Domain;

/// <summary>
/// Target navigation. None of these actions plays audio or commits a point.
/// Boundaries never wrap.
/// </summary>
public sealed class TargetSelector
{
    public TargetSelector()
        : this(TestTarget.Initial)
    {
    }

    public TargetSelector(TestTarget initial)
    {
        if (!initial.IsValid)
        {
            throw new ArgumentException("Initial target is not a valid preset/level.", nameof(initial));
        }

        Current = initial;
    }

    public TestTarget Current { get; private set; }

    public bool MoveFrequencyHigher() => Set(Current with { FrequencyHz = FrequencyPresets.Higher(Current.FrequencyHz) });

    public bool MoveFrequencyLower() => Set(Current with { FrequencyHz = FrequencyPresets.Lower(Current.FrequencyHz) });

    /// <summary>Up key: lowers the level by 5 (moves up the chart).</summary>
    public bool LevelUpKey() => Set(Current with { Level = LevelScale.StepUpOnChart(Current.Level) });

    /// <summary>Down key: raises the level by 5 (moves down the chart).</summary>
    public bool LevelDownKey() => Set(Current with { Level = LevelScale.StepDownOnChart(Current.Level) });

    public bool SelectEar(Ear ear) => Set(Current with { Ear = ear });

    /// <summary>Click on a chart: activate that ear and snap to the closest preset and 5-step value.</summary>
    public bool SelectFromChart(Ear ear, double frequencyHz, double level) =>
        Set(new TestTarget(ear, FrequencyPresets.NearestByLog(frequencyHz), LevelScale.NearestSelectable(level)));

    private bool Set(TestTarget next)
    {
        if (next == Current)
        {
            return false;
        }

        Current = next;
        return true;
    }
}
