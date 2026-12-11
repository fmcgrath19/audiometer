using Audiometer.Domain;

namespace Audiometer.Tests;

public class DomainTests
{
    [Fact]
    public void Phase1_presets_are_exactly_the_specified_integer_frequencies()
    {
        Assert.Equal(new[] { 125, 250, 500, 750, 1000, 1500, 2000, 3000, 4000, 6000, 8000 }, FrequencyPresets.Phase1);
        Assert.DoesNotContain(FrequencyPresets.Phase1, f => f > 8000);
        Assert.Contains(12000, FrequencyPresets.FutureExtendedHighFrequency);
        Assert.DoesNotContain(12500, FrequencyPresets.FutureExtendedHighFrequency);
    }

    [Fact]
    public void Startup_target_is_right_ear_1kHz_level_50()
    {
        Assert.Equal(new TestTarget(Ear.Right, 1000, 50), new TargetSelector().Current);
    }

    [Fact]
    public void Frequency_navigation_does_not_wrap()
    {
        var s = new TargetSelector(new TestTarget(Ear.Right, 8000, 50));
        Assert.False(s.MoveFrequencyHigher());
        Assert.Equal(8000, s.Current.FrequencyHz);
        s = new TargetSelector(new TestTarget(Ear.Right, 125, 50));
        Assert.False(s.MoveFrequencyLower());
        Assert.Equal(125, s.Current.FrequencyHz);
    }

    [Fact]
    public void Frequency_navigation_visits_every_preset_in_order()
    {
        var s = new TargetSelector(new TestTarget(Ear.Left, 125, 50));
        var visited = new List<int> { s.Current.FrequencyHz };
        while (s.MoveFrequencyHigher())
        {
            visited.Add(s.Current.FrequencyHz);
        }

        Assert.Equal(FrequencyPresets.Phase1, visited);
    }

    [Fact]
    public void Up_lowers_and_Down_raises_level_by_5_without_wrapping()
    {
        var s = new TargetSelector();
        Assert.True(s.LevelUpKey());
        Assert.Equal(45, s.Current.Level);
        Assert.True(s.LevelDownKey());
        Assert.True(s.LevelDownKey());
        Assert.Equal(55, s.Current.Level);

        s = new TargetSelector(new TestTarget(Ear.Right, 1000, 0));
        Assert.False(s.LevelUpKey());
        Assert.Equal(0, s.Current.Level);
        s = new TargetSelector(new TestTarget(Ear.Right, 1000, 120));
        Assert.False(s.LevelDownKey());
        Assert.Equal(120, s.Current.Level);
    }

    [Theory]
    [InlineData(-10)]
    [InlineData(-5)]
    [InlineData(125)]
    [InlineData(52)]
    public void Labels_only_and_off_step_levels_are_not_selectable(int level)
    {
        Assert.False(LevelScale.IsSelectable(level));
    }

    [Theory]
    [InlineData(1100, 42.4, 1000, 40)]
    [InlineData(1300, 42.6, 1500, 45)]
    [InlineData(10, -9, 125, 0)]
    [InlineData(20000, 200, 8000, 120)]
    [InlineData(5000, 77.5, 6000, 80)]
    public void Chart_click_snaps_to_closest_preset_and_5_step_value(double hz, double level, int expectedHz, int expectedLevel)
    {
        var s = new TargetSelector();
        s.SelectFromChart(Ear.Left, hz, level);
        Assert.Equal(new TestTarget(Ear.Left, expectedHz, expectedLevel), s.Current);
    }

    [Fact]
    public void Simulated_ceilings_cover_every_preset_on_the_selectable_scale()
    {
        foreach (var hz in FrequencyPresets.Phase1)
        {
            Assert.True(LevelScale.IsSelectable(SimulatedCeilings.Default[hz]));
        }
    }
}
