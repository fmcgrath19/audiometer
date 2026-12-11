namespace Audiometer.ToneGeneration;

/// <summary>Physical output channel index in an interleaved stereo stream.</summary>
public enum StereoChannel
{
    /// <summary>Channel 0 (conventionally the left channel of a stereo jack).</summary>
    Channel0 = 0,

    /// <summary>Channel 1 (conventionally the right channel of a stereo jack).</summary>
    Channel1 = 1,
}

/// <summary>
/// Parameters for one steady pure tone. Amplitude is digital full-scale only (dBFS peak).
/// No conversion to SPL or HL is implied.
/// </summary>
public sealed record ToneSpec
{
    /// <summary>Absolute digital ceiling enforced by the generator regardless of any profile.</summary>
    public const double AbsoluteMaxPeakDbfs = -1.0;

    public required int FrequencyHz { get; init; }
    public required int SampleRate { get; init; }

    /// <summary>Peak amplitude in dBFS (0 dBFS = full-scale sine peak of 1.0).</summary>
    public required double PeakDbfs { get; init; }

    public required StereoChannel Channel { get; init; }

    /// <summary>Raised-cosine rise and fall time. Default 25 ms.</summary>
    public double RampMilliseconds { get; init; } = 25.0;

    public void Validate()
    {
        if (SampleRate is < 8000 or > 384000)
        {
            throw new ArgumentOutOfRangeException(nameof(SampleRate), SampleRate, "Unsupported sample rate.");
        }

        if (FrequencyHz <= 0 || FrequencyHz * 2 >= SampleRate)
        {
            throw new ArgumentOutOfRangeException(nameof(FrequencyHz), FrequencyHz, "Frequency must be positive and below Nyquist.");
        }

        if (double.IsNaN(PeakDbfs) || PeakDbfs > AbsoluteMaxPeakDbfs)
        {
            throw new ArgumentOutOfRangeException(nameof(PeakDbfs), PeakDbfs, $"Peak level must not exceed {AbsoluteMaxPeakDbfs} dBFS.");
        }

        if (RampMilliseconds is < 1 or > 200)
        {
            throw new ArgumentOutOfRangeException(nameof(RampMilliseconds), RampMilliseconds, "Ramp must be 1 to 200 ms.");
        }
    }
}
