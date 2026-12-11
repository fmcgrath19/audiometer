using Audiometer.Domain;

namespace Audiometer.Output;

/// <summary>Snapshot of what to present, taken at key-down.</summary>
public sealed record PresentationRequest(Guid PresentationId, TestTarget Target);

public sealed record OutputStartResult(bool Started, string RouteId, double? DigitalGainDbfs, string? RefusalReason)
{
    public static OutputStartResult Refused(string routeId, string reason) => new(false, routeId, null, reason);
}

public enum OutputFaultKind
{
    RouteChanged,
    GainChanged,
    OutputLost,
    UnsupportedFormat,
    AudioFailure,
}

public sealed class OutputFaultEventArgs : EventArgs
{
    public OutputFaultEventArgs(OutputFaultKind kind, string detail)
    {
        Kind = kind;
        Detail = detail;
    }

    public OutputFaultKind Kind { get; }

    public string Detail { get; }
}

/// <summary>
/// Isolated output seam. Adapters must fail silent: on any doubt, refuse to start or stop
/// and raise <see cref="Faulted"/>. Adapters must never change route, resample or fall back
/// to another endpoint on their own, and must not rely on Windows mute/volume as a safety control.
/// After a fault the adapter stays disarmed until <see cref="TryRearm"/> succeeds.
/// Events must be raised on the thread that owns the presentation state machine.
/// </summary>
public interface IOutputAdapter
{
    /// <summary>Route/configuration identifier stored with every presentation.</summary>
    string RouteId { get; }

    string DisplayName { get; }

    /// <summary>True if this adapter can ever emit sound. Simulation and the Phase 1 bench stub return false.</summary>
    bool EmitsSound { get; }

    bool IsArmed { get; }

    event EventHandler<OutputFaultEventArgs>? Faulted;

    OutputStartResult TryStart(PresentationRequest request);

    /// <summary>Stop with the click-free release ramp. Returns true if a running tone was stopped normally.</summary>
    bool Stop();

    /// <summary>Immediate mute for aborts and faults.</summary>
    void Abort();

    bool TryRearm(out string reason);
}
