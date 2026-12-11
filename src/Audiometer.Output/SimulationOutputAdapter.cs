using Audiometer.Domain;

namespace Audiometer.Output;

/// <summary>
/// "Simulation — no audio". Always available, never touches an audio API and never emits sound.
/// Presentations above the simulated per-frequency ceiling are refused, so the dummy workflow
/// can exercise no-response at the presented ceiling and blocked presentations.
/// Faults can be injected to rehearse the fail-muted workflow.
/// </summary>
public sealed class SimulationOutputAdapter : IOutputAdapter
{
    public const string SimulationRouteId = "SIMULATION-NO-AUDIO";

    private readonly IReadOnlyDictionary<int, int> _ceilings;
    private bool _running;

    public SimulationOutputAdapter(IReadOnlyDictionary<int, int>? ceilings = null)
    {
        _ceilings = ceilings ?? SimulatedCeilings.Default;
    }

    public event EventHandler<OutputFaultEventArgs>? Faulted;

    public string RouteId => SimulationRouteId;

    public string DisplayName => "Simulation — no audio";

    public bool EmitsSound => false;

    public bool IsArmed { get; private set; } = true;

    public bool IsRunning => _running;

    public IReadOnlyDictionary<int, int> Ceilings => _ceilings;

    /// <summary>When true, the next start attempt fails as if the endpoint could not meet the format.</summary>
    public bool SimulateUnsupportedFormat { get; set; }

    public OutputStartResult TryStart(PresentationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var target = request.Target;
        if (!IsArmed)
        {
            return OutputStartResult.Refused(RouteId, "Output is not armed. Re-arm before presenting.");
        }

        if (_running)
        {
            return OutputStartResult.Refused(RouteId, "A presentation is already running.");
        }

        if (!target.IsValid)
        {
            return OutputStartResult.Refused(RouteId, "Target is not a valid preset/level.");
        }

        if (SimulateUnsupportedFormat)
        {
            IsArmed = false;
            return OutputStartResult.Refused(RouteId, "Simulated: endpoint cannot meet the negotiated format. Failed silent.");
        }

        if (!_ceilings.TryGetValue(target.FrequencyHz, out var ceiling))
        {
            return OutputStartResult.Refused(RouteId, $"No simulated ceiling defined for {target.FrequencyHz} Hz.");
        }

        if (target.Level > ceiling)
        {
            return OutputStartResult.Refused(RouteId, $"Above simulated ceiling ({ceiling}) at {target.FrequencyHz} Hz. Not presented.");
        }

        _running = true;
        return new OutputStartResult(true, RouteId, null, null);
    }

    public bool Stop()
    {
        var wasRunning = _running;
        _running = false;
        return wasRunning;
    }

    public void Abort() => _running = false;

    public bool TryRearm(out string reason)
    {
        if (SimulateUnsupportedFormat)
        {
            reason = "Simulated unsupported format is still set.";
            return false;
        }

        IsArmed = true;
        reason = "Simulation output re-armed.";
        return true;
    }

    /// <summary>Inject a fault for rehearsal and tests. The adapter disarms and mutes.</summary>
    public void InjectFault(OutputFaultKind kind, string detail)
    {
        _running = false;
        IsArmed = false;
        Faulted?.Invoke(this, new OutputFaultEventArgs(kind, detail));
    }
}
