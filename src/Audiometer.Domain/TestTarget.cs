namespace Audiometer.Domain;

/// <summary>The operator's current selection: ear, exact preset frequency and level.</summary>
public readonly record struct TestTarget(Ear Ear, int FrequencyHz, int Level)
{
    /// <summary>Startup target: right ear, 1 kHz, level 50 (spec section 2).</summary>
    public static TestTarget Initial { get; } = new(Ear.Right, 1000, 50);

    public bool IsValid => FrequencyPresets.IsPhase1Preset(FrequencyHz) && LevelScale.IsSelectable(Level);

    public override string ToString() => $"{Ear.Label()} | {FrequencyHz} Hz | {Level} ({LevelScale.UnitLabel})";
}
