namespace Audiometer.Domain;

/// <summary>Test ear. Air conduction only in Phase 1.</summary>
public enum Ear
{
    Right,
    Left,
}

public static class EarExtensions
{
    public static string Label(this Ear ear) => ear == Ear.Right ? "RIGHT EAR" : "LEFT EAR";

    public static string Code(this Ear ear) => ear == Ear.Right ? "R" : "L";
}
