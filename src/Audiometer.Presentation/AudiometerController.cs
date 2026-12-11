using Audiometer.Domain;
using Audiometer.Output;
using Audiometer.Storage;

namespace Audiometer.Presentation;

public sealed record CommandResult(bool Ok, string Message)
{
    public static CommandResult Success(string message) => new(true, message);

    public static CommandResult Refused(string message) => new(false, message);
}

/// <summary>
/// Operator workflow: navigation, hold-to-present, S / N / incomplete / unavailable commits and undo.
/// Enforces the stale-target guard: every result needs a presentation at the current target that
/// has not been superseded by a target move or a later attempt, and each presentation supports one commit.
/// </summary>
public sealed class AudiometerController
{
    private readonly IClock _clock;
    private readonly IReadOnlyDictionary<int, int> _ceilings;
    private PresentationRecord? _lastAttempt;
    private bool _lastAttemptConsumed;
    private bool _movedSinceLastAttempt;

    public AudiometerController(IOutputAdapter adapter, IClock? clock = null, SessionDocument? session = null, IReadOnlyDictionary<int, int>? ceilings = null, TimeSpan? safetyTimeout = null)
    {
        _clock = clock ?? SystemClock.Instance;
        _ceilings = ceilings ?? SimulatedCeilings.Default;
        Machine = new PresentationStateMachine(adapter, _clock, safetyTimeout);
        Machine.PresentationFinished += OnPresentationFinished;
        Session = session ?? NewSession(adapter, _ceilings, _clock);
    }

    public event EventHandler? Changed;

    public TargetSelector Selector { get; } = new();

    public PresentationStateMachine Machine { get; }

    public SessionDocument Session { get; private set; }

    public TestTarget Target => Selector.Current;

    public string Status { get; private set; } = "Silent. Simulation — no audio.";

    /// <summary>True when the last command was refused; the UI shows the status as a warning.</summary>
    public bool LastWasRefusal { get; private set; }

    /// <summary>True if S/N would be accepted now (a fresh valid presentation at the current target).</summary>
    public bool HasFreshValidPresentation =>
        _lastAttempt is { IsValidCompleted: true } p && !_lastAttemptConsumed && !_movedSinceLastAttempt && p.Target == Target;

    public static SessionDocument NewSession(IOutputAdapter adapter, IReadOnlyDictionary<int, int> ceilings, IClock clock) => new()
    {
        CreatedUtc = clock.UtcNow,
        OutputMode = adapter.DisplayName,
        RouteId = adapter.RouteId,
        SimulatedCeilings = new Dictionary<int, int>(ceilings),
    };

    public void ReplaceSession(SessionDocument session)
    {
        Session = session ?? throw new ArgumentNullException(nameof(session));
        _lastAttempt = null;
        _lastAttemptConsumed = false;
        Report($"Opened session {session.SessionId}. A new presentation is required before any commit.");
    }

    // ---- Navigation: never plays audio, never commits ----
    public CommandResult FrequencyHigher() => Navigate(Selector.MoveFrequencyHigher, "key");

    public CommandResult FrequencyLower() => Navigate(Selector.MoveFrequencyLower, "key");

    public CommandResult LevelUpKey() => Navigate(Selector.LevelUpKey, "key");

    public CommandResult LevelDownKey() => Navigate(Selector.LevelDownKey, "key");

    public CommandResult SelectEar(Ear ear) => Navigate(() => Selector.SelectEar(ear), "ear-button");

    public CommandResult SelectFromChart(Ear ear, double frequencyHz, double level) =>
        Navigate(() => Selector.SelectFromChart(ear, frequencyHz, level), "chart-click");

    // ---- Presentation ----
    public void SpaceDown(bool isRepeat) => Machine.SpaceDown(Target, isRepeat);

    public void SpaceUp() => Machine.SpaceUp();

    public void Escape() => Machine.Escape();

    public void FocusLost() => Machine.FocusLost();

    public void Tick() => Machine.Tick();

    public CommandResult Rearm()
    {
        var ok = Machine.Rearm(out var message);
        Report(message);
        return new CommandResult(ok, message);
    }

    // ---- Results ----

    /// <summary>S: commit the clinician-confirmed threshold at the last valid presentation.</summary>
    public CommandResult CommitThreshold()
    {
        if (!TryGetFreshValid(out var p, out var refusal))
        {
            return Refuse(refusal);
        }

        return CommitFrom(p, ResultStatus.Threshold, p.Level, null, null);
    }

    /// <summary>N: no response, only valid when the last valid presentation was at the simulated ceiling.</summary>
    public CommandResult CommitNoResponse()
    {
        if (!TryGetFreshValid(out var p, out var refusal))
        {
            return Refuse(refusal);
        }

        var ceiling = CeilingFor(p.FrequencyHz);
        if (p.Level != ceiling)
        {
            return Refuse($"N not recorded: no response is only recorded at the maximum (simulated ceiling) level, {ceiling} at {p.FrequencyHz} Hz. " +
                          $"You presented {p.Level}. Move down to {ceiling}, present again, then press N. Use \"Mark incomplete\" if testing stopped below the maximum.");
        }

        return CommitFrom(p, ResultStatus.NoResponse, p.Level, ceiling, "Simulated ceiling actually presented.");
    }

    /// <summary>Testing stopped below the ceiling: a separate incomplete note, not a threshold.</summary>
    public CommandResult MarkIncomplete()
    {
        if (!TryGetFreshValid(out var p, out var refusal))
        {
            return Refuse(refusal);
        }

        var ceiling = CeilingFor(p.FrequencyHz);
        if (p.Level >= ceiling)
        {
            return Refuse("Last presentation was at the ceiling. Use no response (N) or a threshold (S) instead.");
        }

        return CommitFrom(p, ResultStatus.Incomplete, p.Level, ceiling, $"Testing stopped below the ceiling; last presented {p.Level}.");
    }

    /// <summary>Output blocked/unavailable/failed/never played at this target. Never recorded as no response.</summary>
    public CommandResult MarkUnavailable()
    {
        if (_lastAttempt is not { } p || _lastAttemptConsumed || _movedSinceLastAttempt || p.Target != Target)
        {
            return Refuse("Mark unavailable needs a blocked or failed attempt at the current target. Press Space at this target first.");
        }

        if (p.IsValidCompleted || p.Outcome is PresentationOutcome.AbortedEscape or PresentationOutcome.AbortedFocusLost)
        {
            return Refuse("The last attempt at this target was not blocked by the output. Nothing to mark as unavailable.");
        }

        return CommitFrom(p, ResultStatus.Unavailable, null, null, $"{p.Outcome}: {p.Detail}");
    }

    /// <summary>Undo the last committed point/edit. Never plays audio.</summary>
    public CommandResult Undo()
    {
        var undo = Session.Undo(_clock.UtcNow);
        if (undo is null)
        {
            return Refuse("Nothing to undo.");
        }

        var restored = undo.NewValue is null ? "not tested" : $"{undo.NewValue.Status.Code()} {undo.NewValue.Level}";
        return Ok($"Undone: {undo.Ear.Label()} {undo.FrequencyHz} Hz restored to {restored}.");
    }

    /// <summary>M is reserved; no Phase 1 function.</summary>
    public CommandResult Reserved() => Refuse("M is reserved and has no function in Phase 1.");

    public int CeilingFor(int frequencyHz) => _ceilings[frequencyHz];

    private bool TryGetFreshValid(out PresentationRecord presentation, out string refusal)
    {
        presentation = null!;
        if (Machine.State == PresentationState.Presenting)
        {
            refusal = "Release Space to complete the presentation first.";
            return false;
        }

        if (_lastAttempt is null)
        {
            refusal = "No presentation yet. Hold Space to present the target first.";
            return false;
        }

        if (_lastAttemptConsumed)
        {
            refusal = "That presentation has already been used. Present again before committing.";
            return false;
        }

        if (_movedSinceLastAttempt || _lastAttempt.Target != Target)
        {
            refusal = "Target has moved since the last presentation. Present the current target before committing.";
            return false;
        }

        if (!_lastAttempt.IsValidCompleted)
        {
            refusal = $"The last presentation did not complete ({_lastAttempt.Outcome}). Present again.";
            return false;
        }

        presentation = _lastAttempt;
        refusal = string.Empty;
        return true;
    }

    private CommandResult CommitFrom(PresentationRecord p, ResultStatus status, int? level, int? ceiling, string? note)
    {
        var previous = Session.GetResult(p.Ear, p.FrequencyHz);
        Session.Commit(new ResultEntry
        {
            Ear = p.Ear,
            FrequencyHz = p.FrequencyHz,
            Status = status,
            Level = level,
            PresentedCeiling = ceiling,
            PresentationId = p.Id,
            RouteId = p.RouteId,
            CommittedUtc = _clock.UtcNow,
            Note = note,
        });
        _lastAttemptConsumed = true;
        var replaced = previous is null ? string.Empty : $" (replaced {previous.Status.Code()} {previous.Level})";
        return Ok($"Recorded {status.Code()} {p.Ear.Label()} {p.FrequencyHz} Hz {level}{replaced}.");
    }

    private CommandResult Navigate(Func<bool> move, string source)
    {
        if (Machine.State == PresentationState.Presenting)
        {
            return Refuse("Target is locked while a tone is presented.");
        }

        if (!move())
        {
            return Refuse("At boundary; no change.");
        }

        _movedSinceLastAttempt = true;
        var t = Target;
        Session.SelectionEvents.Add(new SelectionEvent(_clock.UtcNow, t.Ear, t.FrequencyHz, t.Level, source));
        return Ok($"Target {t}.");
    }

    private void OnPresentationFinished(object? sender, PresentationRecord record)
    {
        Session.PresentationEvents.Add(record);
        _lastAttempt = record;
        _lastAttemptConsumed = false;
        _movedSinceLastAttempt = false;
        LastWasRefusal = record.Outcome != PresentationOutcome.Completed;
        Report(Machine.LastMessage ?? string.Empty);
    }

    private CommandResult Ok(string message)
    {
        LastWasRefusal = false;
        Report(message);
        return CommandResult.Success(message);
    }

    private CommandResult Refuse(string message)
    {
        LastWasRefusal = true;
        Report(message);
        return CommandResult.Refused(message);
    }

    private void Report(string message)
    {
        Status = message;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
