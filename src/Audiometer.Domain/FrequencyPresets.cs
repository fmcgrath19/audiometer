namespace Audiometer.Domain;

/// <summary>
/// Exact playable frequency presets in integer Hz (spec section 1).
/// Arbitrary or interpolated target frequencies are not allowed.
/// </summary>
public static class FrequencyPresets
{
    /// <summary>Phase 1 presets, 125 Hz to 8 kHz.</summary>
    public static IReadOnlyList<int> Phase1 { get; } =
        new[] { 125, 250, 500, 750, 1000, 1500, 2000, 3000, 4000, 6000, 8000 };

    /// <summary>
    /// Later-phase presets (spec section 5). Design space only: these are NOT playable
    /// and NOT selectable in Phase 1. 12 kHz is exact (not 12.5 kHz).
    /// </summary>
    public static IReadOnlyList<int> FutureExtendedHighFrequency { get; } =
        new[] { 9000, 10000, 12000, 14000, 15000, 16000 };

    public static bool IsPhase1Preset(int hz) => Phase1.Contains(hz);

    public static int IndexOf(int hz)
    {
        for (var i = 0; i < Phase1.Count; i++)
        {
            if (Phase1[i] == hz)
            {
                return i;
            }
        }

        throw new ArgumentOutOfRangeException(nameof(hz), hz, "Not a Phase 1 frequency preset.");
    }

    /// <summary>Next higher preset; stays at the boundary (no wrap).</summary>
    public static int Higher(int hz) => Phase1[Math.Min(IndexOf(hz) + 1, Phase1.Count - 1)];

    /// <summary>Next lower preset; stays at the boundary (no wrap).</summary>
    public static int Lower(int hz) => Phase1[Math.Max(IndexOf(hz) - 1, 0)];

    /// <summary>Closest preset on a logarithmic frequency scale.</summary>
    public static int NearestByLog(double hz)
    {
        if (double.IsNaN(hz) || hz <= 0)
        {
            return Phase1[0];
        }

        var target = Math.Log2(hz);
        var best = Phase1[0];
        var bestDistance = double.MaxValue;
        foreach (var preset in Phase1)
        {
            var d = Math.Abs(Math.Log2(preset) - target);
            if (d < bestDistance)
            {
                bestDistance = d;
                best = preset;
            }
        }

        return best;
    }
}
