using System.Globalization;
using Audiometer.Domain;
using ScottPlot;

namespace Audiometer.Charting;

/// <summary>Renders an <see cref="EarChartModel"/> and the operator target onto a ScottPlot plot.</summary>
public static class AudiogramPlotter
{
    public static readonly Color GridColour = Color.FromHex("#5A5A5A");
    public static readonly Color MinorGridColour = Color.FromHex("#9A9A9A");
    public static readonly Color RightColour = Color.FromHex("#D00000");
    public static readonly Color LeftColour = Color.FromHex("#0047C8");
    public static readonly Color TargetColour = Color.FromHex("#202020");

    public const double MarkerSize = 15;
    private const double XPadding = 6;

    public static void Render(Plot plot, EarChartModel model, TestTarget? target, bool active, bool synthetic = true)
    {
        ArgumentNullException.ThrowIfNull(plot);
        ArgumentNullException.ThrowIfNull(model);
        plot.Clear();
        plot.Axes.Rules.Clear();
        plot.FigureBackground.Color = Colors.White;
        plot.DataBackground.Color = Colors.White;

        var ear = model.Ear;
        var colour = ear == Ear.Right ? RightColour : LeftColour;
        var title = ear.Label() + (synthetic ? "  (SYNTHETIC)" : string.Empty) + (active ? "  ◀ ACTIVE" : string.Empty);
        plot.Title(title, size: 16);
        plot.Axes.Title.Label.ForeColor = Colors.Black;

        ConfigureAxes(plot);

        // Target pointer first, so committed marks are always drawn on top in their own colour.
        if (target is { } t && t.Ear == ear)
        {
            var tx = AudiogramGeometry.FrequencyToX(t.FrequencyHz);
            var ty = AudiogramGeometry.LevelToY(t.Level);
            var vline = plot.Add.VerticalLine(tx);
            vline.Color = TargetColour.WithAlpha(0.45);
            vline.LinePattern = LinePattern.Dashed;
            vline.LineWidth = 1;
            var hline = plot.Add.HorizontalLine(ty);
            hline.Color = TargetColour.WithAlpha(0.45);
            hline.LinePattern = LinePattern.Dashed;
            hline.LineWidth = 1;
            var pointer = plot.Add.Marker(tx, ty);
            pointer.Shape = MarkerShape.OpenSquare;
            pointer.Size = 28;
            pointer.Color = TargetColour;
            pointer.MarkerLineWidth = 2;
        }

        foreach (var s in model.Segments)
        {
            var line = plot.Add.Line(
                AudiogramGeometry.FrequencyToX(s.FromHz), AudiogramGeometry.LevelToY(s.FromLevel),
                AudiogramGeometry.FrequencyToX(s.ToHz), AudiogramGeometry.LevelToY(s.ToLevel));
            line.LineColor = colour;
            line.LineWidth = 2;
            line.LinePattern = LinePattern.Solid;
        }

        foreach (var m in model.Marks)
        {
            var x = AudiogramGeometry.FrequencyToX(m.FrequencyHz);
            var y = AudiogramGeometry.LevelToY(m.Level);
            var marker = plot.Add.Marker(x, y);
            marker.Shape = ear == Ear.Right ? MarkerShape.OpenCircle : MarkerShape.Eks;
            marker.Size = (float)MarkerSize;
            marker.Color = colour;
            marker.MarkerLineWidth = 2;

            if (m.Kind == MarkKind.NoResponse)
            {
                // No-response arrow from the symbol's lower corner, pointing down and outward
                // (right ear to the left, left ear to the right). Never joined to the threshold line.
                var dx = ear == Ear.Right ? -1.0 : 1.0;
                var start = new Coordinates(x + (dx * 2), y - 2);
                var end = new Coordinates(x + (dx * 6), y - 9);
                var arrow = plot.Add.Arrow(start, end);
                arrow.ArrowLineColor = colour;
                arrow.ArrowFillColor = colour;
                arrow.ArrowLineWidth = 2;
                arrow.ArrowWidth = 2;
                arrow.ArrowheadWidth = 10;
                arrow.ArrowheadLength = 10;
            }
        }
    }

    private static void ConfigureAxes(Plot plot)
    {
        var xTicks = new ScottPlot.TickGenerators.NumericManual();
        foreach (var hz in FrequencyPresets.Phase1)
        {
            var label = hz >= 1000 ? (hz % 1000 == 0 ? $"{hz / 1000}k" : $"{hz / 1000.0:0.#}k") : hz.ToString(CultureInfo.InvariantCulture);
            xTicks.AddMajor(AudiogramGeometry.FrequencyToX(hz), label);
        }

        plot.Axes.Bottom.TickGenerator = xTicks;
        plot.Axes.Bottom.Label.Text = "Frequency (Hz)";

        var yTicks = new ScottPlot.TickGenerators.NumericManual();
        for (var level = LevelScale.ChartTop; level <= LevelScale.ChartBottom; level += LevelScale.MajorGridSpacing)
        {
            yTicks.AddMajor(AudiogramGeometry.LevelToY(level), level.ToString(CultureInfo.InvariantCulture));
        }

        yTicks.AddMinor(AudiogramGeometry.LevelToY(LevelScale.MinorTickLevel));
        plot.Axes.Left.TickGenerator = yTicks;
        plot.Axes.Left.Label.Text = LevelScale.UnitLabel;

        plot.Grid.MajorLineColor = GridColour.WithAlpha(0.55);
        plot.Grid.MajorLineWidth = 1;
        plot.Grid.MinorLineColor = MinorGridColour.WithAlpha(0.35);
        plot.Grid.MinorLineWidth = 1;

        // Normal (non-inverted) axis on negated levels: -10 at the top, 120 at the bottom.
        var xMin = AudiogramGeometry.FrequencyToX(FrequencyPresets.Phase1[0]) - XPadding;
        var xMax = AudiogramGeometry.FrequencyToX(FrequencyPresets.Phase1[^1]) + XPadding;
        var yBottom = AudiogramGeometry.LevelToY(LevelScale.ChartBottom + 2);
        var yTop = AudiogramGeometry.LevelToY(LevelScale.ChartTop - 2);
        plot.Axes.SetLimits(xMin, xMax, yBottom, yTop);

        // Equal units on both axes: 20 dB vertical per octave horizontal (BSA 10.1).
        plot.Axes.SquareUnits();
    }
}
