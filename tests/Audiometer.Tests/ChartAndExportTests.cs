using Audiometer.Charting;
using Audiometer.Domain;
using Audiometer.Storage;

namespace Audiometer.Tests;

public class ChartAndExportTests
{
    private static string FixturePath(string name) => Path.Combine(AppContext.BaseDirectory, "fixtures", name);

    [Fact]
    public void Geometry_gives_20_units_per_octave()
    {
        Assert.Equal(0, AudiogramGeometry.FrequencyToX(125), 9);
        Assert.Equal(20, AudiogramGeometry.FrequencyToX(250), 9);
        Assert.Equal(120, AudiogramGeometry.FrequencyToX(8000), 9);
        Assert.Equal(20, AudiogramGeometry.FrequencyToX(2000) - AudiogramGeometry.FrequencyToX(1000), 9);
        Assert.Equal(1500, AudiogramGeometry.XToFrequency(AudiogramGeometry.FrequencyToX(1500)), 6);
    }

    [Fact]
    public void Synthetic_fixture_loads_and_chart_agrees_with_structured_export()
    {
        var session = SessionStore.Load(FixturePath("synthetic-session-001.audsession.json"));
        Assert.True(session.Synthetic);
        Assert.StartsWith("SYN-", session.SessionId, StringComparison.Ordinal);

        var csv = CsvExporter.Export(session);
        Assert.Equal(File.ReadAllText(FixturePath("synthetic-session-001.csv")).ReplaceLineEndings("\r\n"), csv);
        AssertChartMatchesCsv(session, csv);
    }

    [Fact]
    public void Fixture_covers_every_result_category()
    {
        var session = SessionStore.Load(FixturePath("synthetic-session-001.audsession.json"));
        var csv = CsvExporter.Export(session);
        foreach (var code in new[] { "threshold", "no_response", "incomplete", "blocked_unavailable", "not_tested" })
        {
            Assert.Contains("," + code + ",", csv, StringComparison.Ordinal);
        }

        Assert.All(csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Skip(1), row => Assert.StartsWith("SYNTHETIC,", row, StringComparison.Ordinal));
        Assert.Equal(22, csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Length - 1);
    }

    [Fact]
    public void Charts_render_headlessly()
    {
        var session = SessionStore.Load(FixturePath("synthetic-session-001.audsession.json"));
        var outDir = Environment.GetEnvironmentVariable("AUDIOMETER_RENDER_DIR") ?? Path.GetTempPath();
        Directory.CreateDirectory(outDir);
        foreach (var ear in new[] { Ear.Right, Ear.Left })
        {
            var plot = new ScottPlot.Plot();
            var target = ear == Ear.Right ? new TestTarget(Ear.Right, 2000, 45) : (TestTarget?)null;
            AudiogramPlotter.Render(plot, EarChartModel.Build(session, ear), target, active: ear == Ear.Right);
            var path = Path.Combine(outDir, $"chart-{ear.ToString().ToLowerInvariant()}.png");
            plot.SavePng(path, 520, 600);
            Assert.True(new FileInfo(path).Length > 1000);
        }
    }

    /// <summary>Every threshold/no-response row in the CSV has exactly one chart mark and vice versa.</summary>
    private static void AssertChartMatchesCsv(SessionDocument session, string csv)
    {
        var expected = new HashSet<ChartMark>();
        foreach (var row in csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Skip(1))
        {
            var f = row.Split(',');
            var ear = f[2] == "right" ? Ear.Right : Ear.Left;
            var hz = int.Parse(f[3], System.Globalization.CultureInfo.InvariantCulture);
            switch (f[4])
            {
                case "threshold":
                    expected.Add(new ChartMark(ear, hz, int.Parse(f[5], System.Globalization.CultureInfo.InvariantCulture), MarkKind.Threshold));
                    break;
                case "no_response":
                    expected.Add(new ChartMark(ear, hz, int.Parse(f[7], System.Globalization.CultureInfo.InvariantCulture), MarkKind.NoResponse));
                    break;
            }
        }

        var drawn = EarChartModel.Build(session, Ear.Right).Marks.Concat(EarChartModel.Build(session, Ear.Left).Marks).ToHashSet();
        Assert.Equal(expected, drawn);
    }
}

public class ChartOrientationTests
{
    [Fact]
    public void Level_minus_10_is_drawn_above_0_and_120_is_at_the_bottom_after_rendering()
    {
        var plot = new ScottPlot.Plot();
        AudiogramPlotter.Render(plot, new EarChartModel(Ear.Right, Array.Empty<ChartMark>(), Array.Empty<ChartSegment>()), TestTarget.Initial, active: true);
        plot.GetImageBytes(520, 600, ScottPlot.ImageFormat.Png); // applies axis rules as a real render does

        float PixelY(int level) => plot.GetPixel(new ScottPlot.Coordinates(0, AudiogramGeometry.LevelToY(level))).Y;
        Assert.True(PixelY(-10) < PixelY(0));
        Assert.True(PixelY(0) < PixelY(50));
        Assert.True(PixelY(50) < PixelY(120));

        var limits = plot.Axes.GetLimits();
        Assert.True(AudiogramGeometry.YToLevel(limits.Top) <= -10);
        Assert.True(AudiogramGeometry.YToLevel(limits.Bottom) >= 120);
    }

    [Fact]
    public void Click_position_round_trips_to_level()
    {
        Assert.Equal(70, AudiogramGeometry.YToLevel(AudiogramGeometry.LevelToY(70)));
    }
}
