using Audiometer.Domain;
using Audiometer.Storage;

namespace Audiometer.Charting;

public enum MarkKind
{
    Threshold,
    NoResponse,
}

public sealed record ChartMark(Ear Ear, int FrequencyHz, int Level, MarkKind Kind);

public sealed record ChartSegment(int FromHz, int FromLevel, int ToHz, int ToLevel);

/// <summary>
/// What one ear's chart shows, derived only from saved results (the same data the CSV exports).
/// Thresholds are joined with straight segments; no-response marks are never joined;
/// incomplete, unavailable and untested points draw nothing and break the line.
/// </summary>
public sealed record EarChartModel(Ear Ear, IReadOnlyList<ChartMark> Marks, IReadOnlyList<ChartSegment> Segments)
{
    public static EarChartModel Build(SessionDocument session, Ear ear)
    {
        ArgumentNullException.ThrowIfNull(session);
        var marks = new List<ChartMark>();
        var segments = new List<ChartSegment>();
        ChartMark? previousThreshold = null;
        foreach (var hz in FrequencyPresets.Phase1)
        {
            var r = session.GetResult(ear, hz);
            if (r is null)
            {
                // Not tested: nothing drawn. Does not break the line (no result is implied here).
                continue;
            }

            switch (r.Status)
            {
                case ResultStatus.Threshold when r.Level is { } level:
                    var mark = new ChartMark(ear, hz, level, MarkKind.Threshold);
                    marks.Add(mark);
                    if (previousThreshold is not null)
                    {
                        segments.Add(new ChartSegment(previousThreshold.FrequencyHz, previousThreshold.Level, hz, level));
                    }

                    previousThreshold = mark;
                    break;
                case ResultStatus.NoResponse when r.PresentedCeiling is { } ceiling:
                    marks.Add(new ChartMark(ear, hz, ceiling, MarkKind.NoResponse));
                    previousThreshold = null;
                    break;
                default:
                    // Incomplete / unavailable: not drawn as a mark, and the line is broken.
                    previousThreshold = null;
                    break;
            }
        }

        return new EarChartModel(ear, marks, segments);
    }
}

/// <summary>
/// Chart coordinates. X is octaves above 125 Hz scaled so 1 octave = 20 units; Y is level.
/// Locking equal units on both axes gives 20 dB vertically per octave horizontally.
/// </summary>
public static class AudiogramGeometry
{
    public const double UnitsPerOctave = 20.0;
    public const double ReferenceHz = 125.0;

    public static double FrequencyToX(double hz) => Math.Log2(hz / ReferenceHz) * UnitsPerOctave;

    public static double XToFrequency(double x) => ReferenceHz * Math.Pow(2, x / UnitsPerOctave);

    /// <summary>
    /// Plot Y for a level. Levels are negated so that larger levels sit lower on the chart using a normal
    /// (non-inverted) axis; this keeps -10 at the top and 120 at the bottom on every renderer.
    /// </summary>
    public static double LevelToY(double level) => -level;

    public static double YToLevel(double y) => -y;
}
