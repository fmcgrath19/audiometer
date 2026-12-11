using Audiometer.Domain;
using Audiometer.ToneGeneration;

namespace Audiometer.Tests;

/// <summary>Spec 4C digital tests: frequency, relative 5 dB steps, L/R routing, repeatability, clipping.</summary>
public class ToneGenerationTests
{
    public static IEnumerable<object[]> PresetsAndRates()
    {
        foreach (var rate in new[] { 44100, 48000 })
        {
            foreach (var hz in FrequencyPresets.Phase1)
            {
                yield return new object[] { hz, rate };
            }
        }
    }

    private static float[] Render(ToneSpec spec, int frames, int chunk = 0)
    {
        var src = new SteadyToneSource(spec);
        var buffer = new float[frames * 2];
        if (chunk <= 0)
        {
            src.Read(buffer, 0, frames);
            return buffer;
        }

        for (var done = 0; done < frames; done += chunk)
        {
            src.Read(buffer, done * 2, Math.Min(chunk, frames - done));
        }

        return buffer;
    }

    private static double[] Channel(float[] interleaved, int channel, int skipFrames = 0)
    {
        var n = (interleaved.Length / 2) - skipFrames;
        var result = new double[n];
        for (var i = 0; i < n; i++)
        {
            result[i] = interleaved[((i + skipFrames) * 2) + channel];
        }

        return result;
    }

    private static double Rms(double[] x) => Math.Sqrt(x.Sum(v => v * v) / x.Length);

    /// <summary>Goertzel power estimate at a given frequency.</summary>
    private static double Goertzel(double[] x, double hz, int rate)
    {
        var w = 2 * Math.PI * hz / rate;
        var coeff = 2 * Math.Cos(w);
        double s1 = 0, s2 = 0;
        foreach (var v in x)
        {
            var s0 = v + (coeff * s1) - s2;
            s2 = s1;
            s1 = s0;
        }

        return (s1 * s1) + (s2 * s2) - (coeff * s1 * s2);
    }

    [Theory]
    [MemberData(nameof(PresetsAndRates))]
    public void Frequency_is_exact_preset(int hz, int rate)
    {
        var spec = new ToneSpec { FrequencyHz = hz, SampleRate = rate, PeakDbfs = -20, Channel = StereoChannel.Channel0 };
        var x = Channel(Render(spec, rate * 2), 0, skipFrames: rate);

        // One second of steady state: count positive-going zero crossings.
        var crossings = 0;
        for (var i = 1; i < x.Length; i++)
        {
            if (x[i - 1] < 0 && x[i] >= 0)
            {
                crossings++;
            }
        }

        Assert.InRange(crossings, hz - 1, hz + 1);

        // Spectral check (Hann window): energy at the preset exceeds energy 1/3 octave either side by > 60 dB.
        x = x.Select((v, i) => v * (0.5 - (0.5 * Math.Cos(2 * Math.PI * i / (x.Length - 1))))).ToArray();
        var atTarget = Goertzel(x, hz, rate);
        Assert.True(atTarget > 1e6 * Goertzel(x, hz * Math.Pow(2, 1.0 / 3), rate));
        Assert.True(atTarget > 1e6 * Goertzel(x, hz / Math.Pow(2, 1.0 / 3), rate));
    }

    [Theory]
    [MemberData(nameof(PresetsAndRates))]
    public void Relative_5_dB_steps_are_exact(int hz, int rate)
    {
        double RmsAt(double dbfs) =>
            Rms(Channel(Render(new ToneSpec { FrequencyHz = hz, SampleRate = rate, PeakDbfs = dbfs, Channel = StereoChannel.Channel1 }, rate), 1, skipFrames: rate / 2));

        var previous = RmsAt(-60);
        for (var dbfs = -55.0; dbfs <= -5.0; dbfs += 5)
        {
            var current = RmsAt(dbfs);
            var stepDb = 20 * Math.Log10(current / previous);
            Assert.InRange(stepDb, 4.99, 5.01);
            previous = current;
        }
    }

    [Theory]
    [InlineData(StereoChannel.Channel0)]
    [InlineData(StereoChannel.Channel1)]
    public void Only_the_routed_channel_carries_signal(StereoChannel channel)
    {
        foreach (var hz in FrequencyPresets.Phase1)
        {
            var buffer = Render(new ToneSpec { FrequencyHz = hz, SampleRate = 48000, PeakDbfs = -6, Channel = channel }, 48000);
            var other = Channel(buffer, 1 - (int)channel);
            Assert.All(other, v => Assert.Equal(0.0, v));
            Assert.True(Rms(Channel(buffer, (int)channel)) > 0.1);
        }
    }

    [Fact]
    public void Output_is_repeatable_and_independent_of_buffer_size()
    {
        var spec = new ToneSpec { FrequencyHz = 1000, SampleRate = 48000, PeakDbfs = -10, Channel = StereoChannel.Channel0 };
        var whole = Render(spec, 48000);
        Assert.Equal(whole, Render(spec, 48000));
        Assert.Equal(whole, Render(spec, 48000, chunk: 441));
        Assert.Equal(whole, Render(spec, 48000, chunk: 1));
    }

    [Theory]
    [MemberData(nameof(PresetsAndRates))]
    public void No_sample_exceeds_the_requested_peak(int hz, int rate)
    {
        const double dbfs = ToneSpec.AbsoluteMaxPeakDbfs;
        var buffer = Render(new ToneSpec { FrequencyHz = hz, SampleRate = rate, PeakDbfs = dbfs, Channel = StereoChannel.Channel0 }, rate);
        var limit = SteadyToneSource.DbfsToLinear(dbfs) + 1e-6;
        Assert.All(buffer, v => Assert.InRange(Math.Abs(v), 0, limit));
        Assert.True(limit < 1.0);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-0.5)]
    [InlineData(double.NaN)]
    public void Generator_refuses_levels_without_headroom(double dbfs)
    {
        var spec = new ToneSpec { FrequencyHz = 1000, SampleRate = 48000, PeakDbfs = dbfs, Channel = StereoChannel.Channel0 };
        Assert.Throws<ArgumentOutOfRangeException>(() => new SteadyToneSource(spec));
    }

    [Fact]
    public void Generator_refuses_frequencies_at_or_above_Nyquist()
    {
        var spec = new ToneSpec { FrequencyHz = 24000, SampleRate = 48000, PeakDbfs = -20, Channel = StereoChannel.Channel0 };
        Assert.Throws<ArgumentOutOfRangeException>(() => new SteadyToneSource(spec));
    }

    [Fact]
    public void Start_and_stop_envelopes_are_click_free()
    {
        const int rate = 48000;
        var spec = new ToneSpec { FrequencyHz = 8000, SampleRate = rate, PeakDbfs = -3, Channel = StereoChannel.Channel0 };
        var src = new SteadyToneSource(spec);
        var buffer = new float[rate * 2];
        src.Read(buffer, 0, rate / 2);
        src.RequestStop();
        src.Read(buffer, rate, rate / 2);
        Assert.True(src.IsFinished);

        var x = Channel(buffer, 0);
        Assert.Equal(0.0, x[0]);

        // Rising edge: amplitude envelope grows smoothly; the first ramp-length of samples never jumps by more
        // than the steady-state sine can (no step onset).
        var peak = SteadyToneSource.DbfsToLinear(-3);
        var maxSineStep = peak * 2 * Math.PI * 8000 / rate;
        for (var i = 1; i < x.Length; i++)
        {
            Assert.True(Math.Abs(x[i] - x[i - 1]) <= maxSineStep + 1e-6, $"Discontinuity at sample {i}");
        }

        // After the stop ramp the output is exact silence.
        Assert.All(x.Skip((rate / 2) + src.RampSamples + 1), v => Assert.Equal(0.0, v));

        // Ramp windows: first 1 ms is well below steady peak.
        Assert.True(x.Take(rate / 1000).Max(Math.Abs) < 0.05 * peak);
    }
}
