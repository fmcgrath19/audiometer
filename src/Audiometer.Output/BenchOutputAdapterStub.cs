namespace Audiometer.Output;

/// <summary>
/// Phase 1 bench-mode seam. This build is simulation-only: the stub can never be armed and
/// never emits sound, whatever profile is supplied. A later, separately authorised phase will
/// replace it with a WASAPI (NAudio) adapter that drives <see cref="ToneGeneration.SteadyToneSource"/>.
/// </summary>
public sealed class BenchOutputAdapterStub : IOutputAdapter
{
    public const string DisabledReason = "Bench mode is not available in this build (Phase 1 is simulation only). No sound will be produced.";

    public event EventHandler<OutputFaultEventArgs>? Faulted
    {
        add { }
        remove { }
    }

    public string RouteId => "BENCH-DISABLED";

    public string DisplayName => "Bench (off-ear) — not available in this build";

    public bool EmitsSound => false;

    public bool IsArmed => false;

    /// <summary>Always refuses. Profile problems are reported for information only.</summary>
    public bool TryArm(BenchProfile? profile, out IReadOnlyList<string> reasons)
    {
        var problems = new List<string> { DisabledReason };
        problems.AddRange(BenchProfileValidator.Validate(profile, Domain.FrequencyPresets.Phase1));
        reasons = problems;
        return false;
    }

    public OutputStartResult TryStart(PresentationRequest request) => OutputStartResult.Refused(RouteId, DisabledReason);

    public bool Stop() => false;

    public void Abort()
    {
    }

    public bool TryRearm(out string reason)
    {
        reason = DisabledReason;
        return false;
    }
}
