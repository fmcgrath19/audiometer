namespace Audiometer.Output;

/// <summary>
/// Technician-approved off-ear bench setup (spec section 3). Phase 1 defines the shape only.
/// No default or example values are shipped: no valid profile means no sound.
/// </summary>
public sealed record BenchProfile
{
    public string? ProfileId { get; init; }
    public string? ApprovedBy { get; init; }
    public DateTimeOffset? ApprovedUtc { get; init; }
    public string? PcIdentifier { get; init; }
    public string? AudioDriver { get; init; }
    public string? OutputEndpointId { get; init; }
    public string? CableDescription { get; init; }
    public string? LoadDescription { get; init; }

    /// <summary>Stereo channel index carrying the right ear, 0 or 1.</summary>
    public int? RightEarChannel { get; init; }

    /// <summary>Stereo channel index carrying the left ear, 0 or 1.</summary>
    public int? LeftEarChannel { get; init; }

    public int? SampleRate { get; init; }
    public int? BitsPerSample { get; init; }
    public int? Channels { get; init; }

    /// <summary>Known fixed endpoint gain, as recorded by the technician.</summary>
    public string? FixedGainDescription { get; init; }

    /// <summary>Per-frequency maximum digital peak (dBFS) agreed from electrical measurement.</summary>
    public IReadOnlyDictionary<int, double>? MaxPeakDbfsByFrequency { get; init; }

    public double? SafetyTimeoutSeconds { get; init; }
}

public static class BenchProfileValidator
{
    /// <summary>Returns the list of problems. An empty list means structurally complete, not verified.</summary>
    public static IReadOnlyList<string> Validate(BenchProfile? profile, IEnumerable<int> requiredFrequencies)
    {
        var problems = new List<string>();
        if (profile is null)
        {
            problems.Add("No bench profile loaded.");
            return problems;
        }

        void Require(string? value, string name)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                problems.Add($"{name} is missing.");
            }
        }

        Require(profile.ProfileId, "Profile ID");
        Require(profile.ApprovedBy, "Technician approval");
        Require(profile.PcIdentifier, "PC identifier");
        Require(profile.AudioDriver, "Audio driver");
        Require(profile.OutputEndpointId, "Output endpoint");
        Require(profile.CableDescription, "Cable");
        Require(profile.LoadDescription, "Load");
        Require(profile.FixedGainDescription, "Known fixed gain");
        if (profile.ApprovedUtc is null)
        {
            problems.Add("Approval date is missing.");
        }

        if (profile.RightEarChannel is not (0 or 1) || profile.LeftEarChannel is not (0 or 1) || profile.RightEarChannel == profile.LeftEarChannel)
        {
            problems.Add("Channel mapping must assign right and left ears to different channels 0/1.");
        }

        if (profile.SampleRate is null || profile.BitsPerSample is null || profile.Channels != 2)
        {
            problems.Add("Negotiated format (sample rate, bit depth, 2 channels) is incomplete.");
        }

        if (profile.SafetyTimeoutSeconds is not > 0)
        {
            problems.Add("Safety timeout is missing.");
        }

        foreach (var hz in requiredFrequencies)
        {
            if (profile.MaxPeakDbfsByFrequency is null || !profile.MaxPeakDbfsByFrequency.TryGetValue(hz, out var limit))
            {
                problems.Add($"Electrical limit missing for {hz} Hz.");
            }
            else if (double.IsNaN(limit) || limit > ToneGeneration.ToneSpec.AbsoluteMaxPeakDbfs)
            {
                problems.Add($"Electrical limit for {hz} Hz exceeds the generator ceiling.");
            }
        }

        return problems;
    }
}

/// <summary>Endpoint format check. Bench mode must never silently resample or change format.</summary>
public static class FormatNegotiation
{
    public static bool Matches(BenchProfile profile, int sampleRate, int bitsPerSample, int channels, out string reason)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile.SampleRate == sampleRate && profile.BitsPerSample == bitsPerSample && profile.Channels == channels)
        {
            reason = "Format matches profile.";
            return true;
        }

        reason = $"Endpoint format {sampleRate} Hz/{bitsPerSample}-bit/{channels} ch does not match profile " +
                 $"{profile.SampleRate} Hz/{profile.BitsPerSample}-bit/{profile.Channels} ch. Failed silent; no resampling.";
        return false;
    }
}
