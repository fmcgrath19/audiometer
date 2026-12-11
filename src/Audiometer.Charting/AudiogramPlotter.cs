using Audiometer.Domain;
using ScottPlot;

namespace Audiometer.Charting;

/// <summary>Renders an <see cref="EarChartModel"/> and the operator target onto a ScottPlot plot.</summary>
public static class AudiogramPlotter
{
    public static readonly Color GridColour = Color.FromHex("#5A5A5A");
    public static readonly Color MinorGridColour = Color.FromHex("#9A9A9A");
    public static readonly Color RightColour = Color.FromHex("#C62828");
    public static readonly Color LeftColour = Color.FromHex("#1565C0");
    public static readonly Color TargetColour = Color.FromHex("#E69F00");

    public const double MarkerSize = 14;
    private const double XPadding = 6;

    public static void Render(Plot plot, EarChartModel model, TestTarget? target, bool active, bool synthetic = true)
    {
        ArgumentNullException.ThrowIfNull(plot);
        ArgumentNullException.ThrowIfNull(model);
        plot.Clear();
        plot.FigureBackground.Color = Colors.White;
        plot.DataBackground.Color = Colors.White;

        var ear = model.Ear;
        var colour = ear == Ear.Right ? RightColour : LeftColour;
        var title = ear.Label() + (synthetic ? "  (SYNTHETIC)" : string.Empty) + (active ? "  ◀ ACTIVE" : string.Empty);
        plot.Title(title, size: 16);
        plot.Axes.Title.Label.ForeColor = Colors.Black;

        ConfigureAxes(plot);

        foreach (var s in model.Segments)
        {
            var line = plot.Add.Line(AudiogramGeometry.FrequencyToX(s.FromHz), s.FromLevel, AudiogramGeometry.FrequencyToX(s.ToHz), s.ToLevel);
            line.LineColor = colour;
            line.LineWidth = 2;
            line.LinePattern = LinePattern.Solid;
        }

        foreach (var m in model.Marks)
        {
            var x = AudiogramGeometry.FrequencyToX(m.FrequencyHz);
            var marker = plot.Add.Marker(x, m.Level);
            marker.Shape = ear == Ear.Right ? MarkerShape.OpenCircle : MarkerShape.Eks;
            marker.Size = (float)MarkerSize;
            marker.Color = colour;
            marker.MarkerLineWidth = 2;

            if (m.Kind == MarkKind.NoResponse)
            {
                // Conventional no-response arrow: down and outward (right ear to the left, left ear to the right).
                var dx = ear == Ear.Right ? -4.0 : 4.0;
                var arrow = plot.Add.Arrow(new Coordinates(x, m.Level + 1.5), new Coordinates(x + dx, m.Level + 8));
                arrow.ArrowLineColor = colour;
                arrow.ArrowFillColor = colour;
                arrow.ArrowLineWidth = 2;
                arrow.ArrowWidth = 2;
                arrow.ArrowheadWidth = 10;
                arrow.ArrowheadLength = 10;
            }
        }

        if (target is { } t && t.Ear == ear)
        {
            var tx = AudiogramGeometry.FrequencyToX(t.FrequencyHz);
            var vline = plot.Add.VerticalLine(tx);
            vline.Color = TargetColour.WithAlpha(0.8);
            vline.LinePattern = LinePattern.Dashed;
            vline.LineWidth = 1.5f;
            var hline = plot.Add.HorizontalLine(t.Level);
            hline.Color = TargetColour.WithAlpha(0.8);
            hline.LinePattern = LinePattern.Dashed;
            hline.LineWidth = 1.5f;
            var pointer = plot.Add.Marker(tx, t.Level);
            pointer.Shape = MarkerShape.OpenSquare;
            pointer.Size = 26;
            pointer.Color = TargetColour;
            pointer.MarkerLineWidth = 3;
        }
    }

    private static void ConfigureAxes(Plot plot)
    {
        var xTicks = new ScottPlot.TickGenerators.NumericManual();
        foreach (var hz in FrequencyPresets.Phase1)
        {
            var label = hz >= 1000 ? (hz % 1000 == 0 ? $"{hz / 1000}k" : $"{hz / 1000.0:0.#}k") : hz.ToString(System.Globalization.CultureInfo.InvariantCulture);
            xTicks.AddMajor(AudiogramGeometry.FrequencyToX(hz), label);
        }

        plot.Axes.Bottom.TickGenerator = xTicks;
        plot.Axes.Bottom.Label.Text = "Frequency (Hz)";

        var yTicks = new ScottPlot.TickGenerators.NumericManual();
        for (var level = LevelScale.ChartTop; level <= LevelScale.ChartBottom; level += LevelScale.MajorGridSpacing)
        {
            yTicks.AddMajor(level, level.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        yTicks.AddMinor(LevelScale.MinorTickLevel);
        plot.Axes.Left.TickGenerator = yTicks;
        plot.Axes.Left.Label.Text = LevelScale.UnitLabel;

        plot.Grid.MajorLineColor = GridColour.WithAlpha(0.55);
        plot.Grid.MajorLineWidth = 1;
        plot.Grid.MinorLineColor = MinorGridColour.WithAlpha(0.35);
        plot.Grid.MinorLineWidth = 1;

        // Level increases downwards: top = -10, bottom = 120.
        var xMin = AudiogramGeometry.FrequencyToX(FrequencyPresets.Phase1[0]) - XPadding;
        var xMax = AudiogramGeometry.FrequencyToX(FrequencyPresets.Phase1[^1]) + XPadding;
        plot.Axes.SetLimits(xMin, xMax, LevelScale.ChartBottom + 2, LevelScale.ChartTop - 2);

        // Equal units on both axes: 20 dB vertical per octave horizontal.
        plot.Axes.SquareUnits();
    }
}
