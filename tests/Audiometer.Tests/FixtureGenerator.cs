using Audiometer.Domain;
using Audiometer.Storage;

namespace Audiometer.Tests;

/// <summary>
/// Regenerates the synthetic fixture by driving the real simulation workflow.
/// Runs only when AUDIOMETER_REGENERATE_FIXTURE is set to the repository's fixtures directory.
/// </summary>
public class FixtureGenerator
{
    [Fact]
    public void Regenerate_synthetic_fixture_when_requested()
    {
        var dir = Environment.GetEnvironmentVariable("AUDIOMETER_REGENERATE_FIXTURE");
        if (string.IsNullOrEmpty(dir))
        {
            return;
        }

        var (c, adapter, clock) = Harness.Create();
        c.Session.SessionId = "SYN-0001DEMO";
        c.Session.CreatedUtc = clock.UtcNow;

        void Threshold(Ear ear, int hz, int level)
        {
            Harness.GoTo(c, ear, hz, level);
            Harness.Present(c, clock);
            Assert.True(c.CommitThreshold().Ok);
            clock.Advance(TimeSpan.FromSeconds(5));
        }

        // Right ear: synthetic sloping pattern, one replaced point, NR at 8 kHz ceiling.
        Threshold(Ear.Right, 1000, 20);
        Threshold(Ear.Right, 2000, 30);
        Threshold(Ear.Right, 2000, 25); // replaces 30
        Threshold(Ear.Right, 4000, 50);
        Threshold(Ear.Right, 500, 15);
        Threshold(Ear.Right, 250, 15);
        Threshold(Ear.Right, 6000, 70);
        Harness.GoTo(c, Ear.Right, 8000, SimulatedCeilings.Default[8000]);
        Harness.Present(c, clock);
        Assert.True(c.CommitNoResponse().Ok);

        // Left ear: thresholds, one incomplete, one blocked/unavailable, 750/1500/3000 untested.
        Threshold(Ear.Left, 1000, 25);
        Threshold(Ear.Left, 2000, 35);
        Threshold(Ear.Left, 4000, 60);
        Threshold(Ear.Left, 500, 20);
        Harness.GoTo(c, Ear.Left, 6000, 80);
        Harness.Present(c, clock);
        Assert.True(c.MarkIncomplete().Ok);
        Harness.GoTo(c, Ear.Left, 125, 75); // above simulated ceiling: blocked, never played
        Harness.Present(c, clock);
        Assert.True(c.MarkUnavailable().Ok);
        Threshold(Ear.Left, 8000, 85);

        // Undo demonstration: commit and undo one point.
        Threshold(Ear.Left, 250, 40);
        Assert.True(c.Undo().Ok);

        Assert.False(adapter.IsRunning);
        SessionStore.Save(c.Session, Path.Combine(dir, "synthetic-session-001.audsession.json"));
        File.WriteAllText(Path.Combine(dir, "synthetic-session-001.csv"), CsvExporter.Export(c.Session));
    }
}
