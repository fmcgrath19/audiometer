namespace Audiometer.Domain;

/// <summary>
/// Recorded result category for one ear/frequency. "Not tested" is the absence of a result
/// and is never stored as a result; it is exported explicitly.
/// </summary>
public enum ResultStatus
{
    /// <summary>Clinician-confirmed lowest reliably detected level at a valid completed presentation.</summary>
    Threshold,

    /// <summary>No response at the (simulated) ceiling actually presented.</summary>
    NoResponse,

    /// <summary>Testing stopped below the ceiling. A note, not a threshold.</summary>
    Incomplete,

    /// <summary>Output was blocked, unavailable, failed or never played. Never a no-response.</summary>
    Unavailable,
}

public static class ResultStatusExtensions
{
    public const string NotTestedCode = "not_tested";

    public static string Code(this ResultStatus status) => status switch
    {
        ResultStatus.Threshold => "threshold",
        ResultStatus.NoResponse => "no_response",
        ResultStatus.Incomplete => "incomplete",
        ResultStatus.Unavailable => "blocked_unavailable",
        _ => throw new ArgumentOutOfRangeException(nameof(status)),
    };
}

/// <summary>How a presentation attempt ended.</summary>
public enum PresentationOutcome
{
    /// <summary>Tone started and was stopped by key release. The only valid outcome.</summary>
    Completed,

    AbortedEscape,
    AbortedFocusLost,
    AbortedSafetyTimeout,
    AbortedRouteChange,
    AbortedOutputFault,

    /// <summary>Output refused to start (e.g. above simulated ceiling, not armed, no profile). Never played.</summary>
    Blocked,
}

/// <summary>One presentation attempt. Target values are the snapshot taken at key-down.</summary>
public sealed record PresentationRecord
{
    public required Guid Id { get; init; }
    public required Ear Ear { get; init; }
    public required int FrequencyHz { get; init; }
    public required int Level { get; init; }
    public string LevelUnit { get; init; } = LevelScale.UnitCode;

    /// <summary>Actual digital gain in dBFS, if the output path defines one. Null in simulation.</summary>
    public double? DigitalGainDbfs { get; init; }

    public required string RouteId { get; init; }
    public required DateTimeOffset RequestedUtc { get; init; }

    /// <summary>When the adapter confirmed the tone started. Null if it never started.</summary>
    public DateTimeOffset? StartedUtc { get; init; }

    public DateTimeOffset? EndedUtc { get; init; }
    public PresentationOutcome? Outcome { get; init; }
    public string? Detail { get; init; }
    public bool Synthetic { get; init; } = true;

    public bool IsValidCompleted => Outcome == PresentationOutcome.Completed && StartedUtc is not null && EndedUtc is not null;

    public TestTarget Target => new(Ear, FrequencyHz, Level);
}
