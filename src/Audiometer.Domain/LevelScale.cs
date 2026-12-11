namespace Audiometer.Domain;

/// <summary>
/// Provisional level scale (spec section 1). This is NOT dB HL and NOT dB SPL.
/// No conversion between this scale and dBFS, SPL or HL is defined in Phase 1.
/// </summary>
public static class LevelScale
{
    public const string UnitLabel = "Prototype level (unverified)";

    /// <summary>Short unit code used in records and CSV.</summary>
    public const string UnitCode = "prototype_level_unverified";

    public const int MinSelectable = 0;
    public const int MaxSelectable = 120;
    public const int Step = 5;

    /// <summary>Top of the chart. -10 and -5 are labels only in this version.</summary>
    public const int ChartTop = -10;

    /// <summary>-5 is drawn as a minor tick.</summary>
    public const int MinorTickLevel = -5;

    /// <summary>Chart boundary. Not a physical output target.</summary>
    public const int ChartBottom = 120;

    public const int MajorGridSpacing = 10;

    public static bool IsSelectable(int level) =>
        level >= MinSelectable && level <= MaxSelectable && level % Step == 0;

    /// <summary>Up arrow: lower the level number by one step (no wrap).</summary>
    public static int StepUpOnChart(int level) => Math.Max(MinSelectable, level - Step);

    /// <summary>Down arrow: raise the level number by one step (no wrap).</summary>
    public static int StepDownOnChart(int level) => Math.Min(MaxSelectable, level + Step);

    /// <summary>Closest selectable 5-step value, clamped to 0..120.</summary>
    public static int NearestSelectable(double level)
    {
        if (double.IsNaN(level))
        {
            return MinSelectable;
        }

        var rounded = (int)(Math.Round(level / Step, MidpointRounding.AwayFromZero) * Step);
        return Math.Clamp(rounded, MinSelectable, MaxSelectable);
    }
}
