using Audiometer.Domain;
using Audiometer.Output;
using Audiometer.Presentation;

namespace Audiometer.Tests;

/// <summary>Spec 4C: press/hold/release, auto-repeat suppression and fail-muted handling.</summary>
public class PresentationStateMachineTests
{
    private readonly FakeClock _clock = new();
    private readonly SimulationOutputAdapter _adapter = new();
    private readonly List<PresentationRecord> _finished = new();
    private readonly PresentationStateMachine _sm;
    private readonly TestTarget _target = new(Ear.Right, 1000, 50);

    public PresentationStateMachineTests()
    {
        _sm = new PresentationStateMachine(_adapter, _clock, safetyTimeout: TimeSpan.FromSeconds(10));
        _sm.PresentationFinished += (_, r) => _finished.Add(r);
    }

    [Fact]
    public void Starts_silent_and_ready()
    {
        Assert.Equal(PresentationState.Ready, _sm.State);
        Assert.False(_adapter.IsRunning);
        Assert.False(_adapter.EmitsSound);
        Assert.Empty(_finished);
    }

    [Fact]
    public void Hold_presents_and_release_completes_one_valid_presentation()
    {
        _sm.SpaceDown(_target, isRepeat: false);
        Assert.Equal(PresentationState.Presenting, _sm.State);
        Assert.True(_adapter.IsRunning);
        _clock.Advance(TimeSpan.FromSeconds(1));
        _sm.SpaceUp();
        Assert.False(_adapter.IsRunning);
        var r = Assert.Single(_finished);
        Assert.Equal(PresentationOutcome.Completed, r.Outcome);
        Assert.True(r.IsValidCompleted);
        Assert.Equal(_target, r.Target);
        Assert.Equal(TimeSpan.FromSeconds(1), r.EndedUtc - r.StartedUtc);
    }

    [Fact]
    public void Auto_repeat_and_second_press_during_hold_do_not_retrigger()
    {
        _sm.SpaceDown(_target, isRepeat: false);
        var active = _sm.Active!.Id;
        for (var i = 0; i < 20; i++)
        {
            _sm.SpaceDown(_target with { Level = 70 }, isRepeat: true);
        }

        _sm.SpaceDown(_target with { Level = 70 }, isRepeat: false);
        Assert.Equal(active, _sm.Active!.Id);
        Assert.Equal(50, _sm.Active.Level);
        _sm.SpaceUp();
        Assert.Single(_finished);
    }

    [Fact]
    public void Repeat_events_alone_never_start_a_tone()
    {
        _sm.SpaceDown(_target, isRepeat: true);
        Assert.Equal(PresentationState.Ready, _sm.State);
        Assert.False(_adapter.IsRunning);
    }

    [Fact]
    public void Escape_stops_and_requires_fresh_release_and_press()
    {
        _sm.SpaceDown(_target, isRepeat: false);
        _sm.Escape();
        Assert.False(_adapter.IsRunning);
        Assert.Equal(PresentationState.AwaitingRelease, _sm.State);
        Assert.Equal(PresentationOutcome.AbortedEscape, _finished.Single().Outcome);
        Assert.False(_finished.Single().IsValidCompleted);

        _sm.SpaceDown(_target, isRepeat: true);
        Assert.False(_adapter.IsRunning);
        _sm.SpaceUp();
        Assert.Equal(PresentationState.Ready, _sm.State);
        Assert.Single(_finished);

        _sm.SpaceDown(_target, isRepeat: false);
        Assert.True(_adapter.IsRunning);
    }

    [Fact]
    public void Focus_loss_stops_immediately()
    {
        _sm.SpaceDown(_target, isRepeat: false);
        _sm.FocusLost();
        Assert.False(_adapter.IsRunning);
        Assert.Equal(PresentationOutcome.AbortedFocusLost, _finished.Single().Outcome);

        // Key still held when focus returns: Windows reports it as auto-repeat, which is ignored.
        _sm.SpaceDown(_target, isRepeat: true);
        Assert.False(_adapter.IsRunning);
    }

    [Theory]
    [InlineData(OutputFaultKind.OutputLost)]
    [InlineData(OutputFaultKind.AudioFailure)]
    [InlineData(OutputFaultKind.RouteChanged)]
    [InlineData(OutputFaultKind.GainChanged)]
    public void Fault_mutes_requires_explicit_rearm_and_never_resumes(OutputFaultKind kind)
    {
        _sm.SpaceDown(_target, isRepeat: false);
        _adapter.InjectFault(kind, "test");
        Assert.False(_adapter.IsRunning);
        Assert.Equal(PresentationState.NeedsRearm, _sm.State);
        Assert.False(_finished.Single().IsValidCompleted);

        // Release and a fresh press are still blocked until re-armed; nothing plays.
        _sm.SpaceUp();
        _sm.SpaceDown(_target, isRepeat: false);
        Assert.False(_adapter.IsRunning);
        Assert.Equal(PresentationOutcome.Blocked, _finished.Last().Outcome);
        _sm.SpaceUp();

        Assert.True(_sm.Rearm(out _));
        Assert.Equal(PresentationState.Ready, _sm.State);
        Assert.False(_adapter.IsRunning);
        _sm.SpaceDown(_target, isRepeat: false);
        Assert.True(_adapter.IsRunning);
    }

    [Fact]
    public void Rearm_while_key_held_still_requires_release()
    {
        _sm.SpaceDown(_target, isRepeat: false);
        _adapter.InjectFault(OutputFaultKind.OutputLost, "unplugged");
        Assert.True(_sm.Rearm(out _));
        Assert.Equal(PresentationState.AwaitingRelease, _sm.State);
        Assert.False(_adapter.IsRunning);
    }

    [Fact]
    public void Unsupported_format_fails_silent_with_reason_and_needs_rearm()
    {
        _adapter.SimulateUnsupportedFormat = true;
        _sm.SpaceDown(_target, isRepeat: false);
        Assert.False(_adapter.IsRunning);
        var r = _finished.Single();
        Assert.Equal(PresentationOutcome.Blocked, r.Outcome);
        Assert.Null(r.StartedUtc);
        Assert.Contains("format", r.Detail, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(PresentationState.NeedsRearm, _sm.State);
        Assert.False(_sm.Rearm(out _));
        _adapter.SimulateUnsupportedFormat = false;
        Assert.True(_sm.Rearm(out _));
    }

    [Fact]
    public void Route_change_notification_stops_and_requires_rearm()
    {
        _sm.SpaceDown(_target, isRepeat: false);
        _sm.RouteChanged("Default device changed");
        Assert.False(_adapter.IsRunning);
        Assert.Equal(PresentationOutcome.AbortedRouteChange, _finished.Single().Outcome);
        Assert.Equal(PresentationState.NeedsRearm, _sm.State);
    }

    [Fact]
    public void Safety_timeout_stops_the_tone()
    {
        _sm.SpaceDown(_target, isRepeat: false);
        _clock.Advance(TimeSpan.FromSeconds(9));
        _sm.Tick();
        Assert.True(_adapter.IsRunning);
        _clock.Advance(TimeSpan.FromSeconds(1));
        _sm.Tick();
        Assert.False(_adapter.IsRunning);
        Assert.Equal(PresentationOutcome.AbortedSafetyTimeout, _finished.Single().Outcome);
        Assert.Equal(PresentationState.AwaitingRelease, _sm.State);
    }

    [Fact]
    public void Above_ceiling_is_blocked_and_never_recorded_as_played()
    {
        _sm.SpaceDown(_target with { FrequencyHz = 8000, Level = 120 }, isRepeat: false);
        Assert.False(_adapter.IsRunning);
        var r = _finished.Single();
        Assert.Equal(PresentationOutcome.Blocked, r.Outcome);
        Assert.Null(r.StartedUtc);
        Assert.False(r.IsValidCompleted);
        Assert.Equal(PresentationState.AwaitingRelease, _sm.State);
    }

    [Fact]
    public void Release_when_adapter_was_not_running_is_not_a_completed_presentation()
    {
        _sm.SpaceDown(_target, isRepeat: false);
        _adapter.Abort(); // output silently stopped without a fault event
        _sm.SpaceUp();
        var r = _finished.Single();
        Assert.NotEqual(PresentationOutcome.Completed, r.Outcome);
        Assert.False(r.IsValidCompleted);
        Assert.Equal(PresentationState.NeedsRearm, _sm.State);
    }

    [Fact]
    public void Bench_stub_cannot_arm_or_start_even_with_a_complete_profile()
    {
        var bench = new BenchOutputAdapterStub();
        var profile = new BenchProfile
        {
            ProfileId = "P1", ApprovedBy = "Tech", ApprovedUtc = DateTimeOffset.UtcNow, PcIdentifier = "PC", AudioDriver = "Drv",
            OutputEndpointId = "EP", CableDescription = "Cable", LoadDescription = "Load", FixedGainDescription = "Gain",
            RightEarChannel = 1, LeftEarChannel = 0, SampleRate = 48000, BitsPerSample = 24, Channels = 2, SafetyTimeoutSeconds = 10,
            MaxPeakDbfsByFrequency = FrequencyPresets.Phase1.ToDictionary(f => f, _ => -40.0),
        };
        Assert.Empty(BenchProfileValidator.Validate(profile, FrequencyPresets.Phase1));
        Assert.False(bench.TryArm(profile, out var reasons));
        Assert.Contains(BenchOutputAdapterStub.DisabledReason, reasons);
        Assert.False(bench.EmitsSound);
        Assert.False(bench.IsArmed);

        var sm = new PresentationStateMachine(bench, _clock);
        Assert.Equal(PresentationState.NeedsRearm, sm.State);
        PresentationRecord? record = null;
        sm.PresentationFinished += (_, r) => record = r;
        sm.SpaceDown(_target, isRepeat: false);
        Assert.Equal(PresentationOutcome.Blocked, record!.Outcome);
        Assert.False(sm.Rearm(out _));
    }

    [Fact]
    public void Bench_profile_validation_rejects_missing_or_permissive_values()
    {
        Assert.NotEmpty(BenchProfileValidator.Validate(null, FrequencyPresets.Phase1));
        var problems = BenchProfileValidator.Validate(new BenchProfile { MaxPeakDbfsByFrequency = new Dictionary<int, double> { [1000] = 0 } }, FrequencyPresets.Phase1);
        Assert.Contains(problems, p => p.Contains("1000 Hz exceeds", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("125 Hz", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("Channel mapping", StringComparison.Ordinal));
    }

    [Fact]
    public void Format_mismatch_is_reported_and_never_resampled()
    {
        var profile = new BenchProfile { SampleRate = 48000, BitsPerSample = 24, Channels = 2 };
        Assert.True(FormatNegotiation.Matches(profile, 48000, 24, 2, out _));
        Assert.False(FormatNegotiation.Matches(profile, 44100, 24, 2, out var reason));
        Assert.Contains("no resampling", reason, StringComparison.Ordinal);
    }
}
