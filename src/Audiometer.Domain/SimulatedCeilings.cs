namespace Audiometer.Domain;

/// <summary>
/// Simulated per-frequency maximum presentable levels for the dummy workflow only.
/// SYNTHETIC values on the provisional scale: they are not a statement of any real
/// device's output capability and must never be used as bench or clinical limits.
/// </summary>
public static class SimulatedCeilings
{
    public static IReadOnlyDictionary<int, int> Default { get; } = new Dictionary<int, int>
    {
        [125] = 70,
        [250] = 90,
        [500] = 110,
        [750] = 115,
        [1000] = 120,
        [1500] = 120,
        [2000] = 120,
        [3000] = 120,
        [4000] = 115,
        [6000] = 100,
        [8000] = 90,
    };
}
