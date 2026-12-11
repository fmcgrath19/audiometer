using Audiometer.Output;
using Audiometer.Presentation;

namespace Audiometer.Tests;

internal sealed class FakeClock : IClock
{
    public DateTimeOffset UtcNow { get; set; } = new(2026, 12, 11, 10, 0, 0, TimeSpan.Zero);

    public void Advance(TimeSpan by) => UtcNow += by;
}

internal static class Harness
{
    public static (AudiometerController Controller, SimulationOutputAdapter Adapter, FakeClock Clock) Create(TimeSpan? safetyTimeout = null)
    {
        var clock = new FakeClock();
        var adapter = new SimulationOutputAdapter();
        var controller = new AudiometerController(adapter, clock, safetyTimeout: safetyTimeout);
        return (controller, adapter, clock);
    }

    /// <summary>Hold Space for 1.5 s then release.</summary>
    public static void Present(AudiometerController c, FakeClock clock)
    {
        c.SpaceDown(isRepeat: false);
        clock.Advance(TimeSpan.FromMilliseconds(1500));
        c.SpaceUp();
    }

    public static void GoTo(AudiometerController c, Audiometer.Domain.Ear ear, int hz, int level)
    {
        c.SelectFromChart(ear, hz, level);
        Assert.Equal(new Audiometer.Domain.TestTarget(ear, hz, level), c.Target);
    }
}
