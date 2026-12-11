using Audiometer.Domain;
using Audiometer.Output;

namespace Audiometer.Presentation;

public enum PresentationState
{
    /// <summary>Silent and armed. A fresh Space press may start a tone.</summary>
    Ready,

    /// <summary>One steady tone is active for the snapshot taken at key-down.</summary>
    Presenting,

    /// <summary>Silent. The current Space hold must be released before another press counts.</summary>
    AwaitingRelease,

    /// <summary>Silent after a fault or route change. Explicit re-arming is required.</summary>
    NeedsRearm,
}

/// <summary>
/// Hold-to-present state machine (spec section 2). Single-threaded: call from the UI thread only.
/// It decides when the output may start or must stop; it never generates audio itself.
/// </summary>
public sealed class PresentationStateMachine
{
    private readonly IOutputAdapter _adapter;
    private readonly IClock _clock;
    private PresentationRecord? _active;
    private bool _spaceHeld;

    public PresentationStateMachine(IOutputAdapter adapter, IClock clock, TimeSpan? safetyTimeout = null)
    {
        _adapter = adapter ?? throw new ArgumentNullException(nameof(adapter));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        SafetyTimeout = safetyTimeout;
        _adapter.Faulted += OnAdapterFaulted;
        State = _adapter.IsArmed ? PresentationState.Ready : PresentationState.NeedsRearm;
    }

    /// <summary>Raised when any presentation attempt finishes (including blocked and aborted ones).</summary>
    public event EventHandler<PresentationRecord>? PresentationFinished;

    public event EventHandler? StateChanged;

    public PresentationState State { get; private set; }

    public TimeSpan? SafetyTimeout { get; }

    public IOutputAdapter Adapter => _adapter;

    /// <summary>The snapshot being presented, if any.</summary>
    public PresentationRecord? Active => _active;

    public string? LastMessage { get; private set; }

    /// <summary>Space key-down. Auto-repeat and presses during a hold are ignored (no retrigger).</summary>
    public void SpaceDown(TestTarget target, bool isRepeat)
    {
        if (isRepeat || _spaceHeld)
        {
            return;
        }

        _spaceHeld = true;
        var now = _clock.UtcNow;
        var record = new PresentationRecord
        {
            Id = Guid.NewGuid(),
            Ear = target.Ear,
            FrequencyHz = target.FrequencyHz,
            Level = target.Level,
            RouteId = _adapter.RouteId,
            RequestedUtc = now,
        };

        switch (State)
        {
            case PresentationState.Presenting:
            case PresentationState.AwaitingRelease:
                return;
            case PresentationState.NeedsRearm:
                Finish(record with { EndedUtc = now, Outcome = PresentationOutcome.Blocked, Detail = "Output requires explicit re-arming." }, PresentationState.NeedsRearm);
                return;
        }

        if (!target.IsValid)
        {
            Finish(record with { EndedUtc = now, Outcome = PresentationOutcome.Blocked, Detail = "Invalid target." }, PresentationState.AwaitingRelease);
            return;
        }

        var result = _adapter.TryStart(new PresentationRequest(record.Id, target));
        if (!result.Started)
        {
            var next = _adapter.IsArmed ? PresentationState.AwaitingRelease : PresentationState.NeedsRearm;
            Finish(record with { RouteId = result.RouteId, EndedUtc = now, Outcome = PresentationOutcome.Blocked, Detail = result.RefusalReason }, next);
            return;
        }

        _active = record with { RouteId = result.RouteId, DigitalGainDbfs = result.DigitalGainDbfs, StartedUtc = now };
        LastMessage = $"Presenting {target}.";
        SetState(PresentationState.Presenting);
    }

    /// <summary>Space key-up. Ends a valid presentation, or clears the need for a fresh release.</summary>
    public void SpaceUp()
    {
        _spaceHeld = false;
        switch (State)
        {
            case PresentationState.Presenting:
                var stoppedNormally = _adapter.Stop();
                var active = _active!;
                _active = null;
                if (stoppedNormally)
                {
                    Finish(active with { EndedUtc = _clock.UtcNow, Outcome = PresentationOutcome.Completed }, PresentationState.Ready);
                }
                else
                {
                    Finish(active with { EndedUtc = _clock.UtcNow, Outcome = PresentationOutcome.AbortedOutputFault, Detail = "Output was not running at release." }, PresentationState.NeedsRearm);
                }

                break;
            case PresentationState.AwaitingRelease:
                SetState(PresentationState.Ready);
                break;
        }
    }

    public void Escape() => AbortActive(PresentationOutcome.AbortedEscape, "Stopped by Escape.", keyMayStillBeHeld: true);

    /// <summary>Window lost focus. Key-up may never arrive, so the next non-repeat press counts as fresh.</summary>
    public void FocusLost()
    {
        AbortActive(PresentationOutcome.AbortedFocusLost, "Stopped: application lost focus.", keyMayStillBeHeld: false);
        _spaceHeld = false;
        if (State == PresentationState.AwaitingRelease)
        {
            SetState(PresentationState.Ready);
        }
    }

    /// <summary>A detectable route/gain change. Always requires re-arming.</summary>
    public void RouteChanged(string detail)
    {
        _adapter.Abort();
        if (_active is not null)
        {
            var active = _active;
            _active = null;
            Finish(active with { EndedUtc = _clock.UtcNow, Outcome = PresentationOutcome.AbortedRouteChange, Detail = detail }, PresentationState.NeedsRearm);
        }
        else
        {
            LastMessage = detail;
            SetState(PresentationState.NeedsRearm);
        }
    }

    /// <summary>Periodic check for the configured safety timeout. Does not generate audio.</summary>
    public void Tick()
    {
        if (State == PresentationState.Presenting && SafetyTimeout is { } limit && _active?.StartedUtc is { } started
            && _clock.UtcNow - started >= limit)
        {
            AbortActive(PresentationOutcome.AbortedSafetyTimeout, $"Stopped: safety timeout ({limit.TotalSeconds:0.#} s).", keyMayStillBeHeld: true);
        }
    }

    public bool Rearm(out string message)
    {
        if (State != PresentationState.NeedsRearm)
        {
            message = "Output is already armed.";
            return true;
        }

        if (!_adapter.TryRearm(out message))
        {
            LastMessage = message;
            return false;
        }

        LastMessage = message;
        SetState(_spaceHeld ? PresentationState.AwaitingRelease : PresentationState.Ready);
        return true;
    }

    private void OnAdapterFaulted(object? sender, OutputFaultEventArgs e)
    {
        var outcome = e.Kind is OutputFaultKind.RouteChanged or OutputFaultKind.GainChanged
            ? PresentationOutcome.AbortedRouteChange
            : PresentationOutcome.AbortedOutputFault;
        _adapter.Abort();
        var detail = $"{e.Kind}: {e.Detail}";
        if (_active is not null)
        {
            var active = _active;
            _active = null;
            Finish(active with { EndedUtc = _clock.UtcNow, Outcome = outcome, Detail = detail }, PresentationState.NeedsRearm);
        }
        else
        {
            LastMessage = detail;
            SetState(PresentationState.NeedsRearm);
        }
    }

    private void AbortActive(PresentationOutcome outcome, string detail, bool keyMayStillBeHeld)
    {
        if (State != PresentationState.Presenting || _active is null)
        {
            return;
        }

        _adapter.Abort();
        var active = _active;
        _active = null;
        var next = keyMayStillBeHeld && _spaceHeld ? PresentationState.AwaitingRelease : PresentationState.Ready;
        Finish(active with { EndedUtc = _clock.UtcNow, Outcome = outcome, Detail = detail }, next);
    }

    private void Finish(PresentationRecord record, PresentationState next)
    {
        LastMessage = record.Outcome == PresentationOutcome.Completed
            ? $"Presentation complete: {record.Target}."
            : $"{record.Outcome}: {record.Detail}";
        SetState(next);
        PresentationFinished?.Invoke(this, record);
    }

    private void SetState(PresentationState next)
    {
        if (State == next)
        {
            return;
        }

        State = next;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }
}
