namespace Audiometer.ToneGeneration;

/// <summary>
/// Deterministic steady pure-tone source for an interleaved stereo float stream.
/// Uses a phase accumulator (so phase is continuous across buffer boundaries) and
/// raised-cosine start/stop envelopes. Only the routed channel carries signal; the
/// other channel is written as exact digital zero.
/// The audio thread pulls samples via <see cref="Read"/>; no UI timer is involved.
/// </summary>
public sealed class SteadyToneSource
{
    private readonly double _phaseIncrement;
    private readonly double _peak;
    private readonly int _rampSamples;
    private readonly int _activeChannel;
    private double _phase;
    private int _rampPosition;
    private EnvelopeStage _stage = EnvelopeStage.Rising;
    private double _releaseStartGain;

    public SteadyToneSource(ToneSpec spec)
    {
        ArgumentNullException.ThrowIfNull(spec);
        spec.Validate();
        Spec = spec;
        _phaseIncrement = (double)spec.FrequencyHz / spec.SampleRate;
        _peak = DbfsToLinear(spec.PeakDbfs);
        _rampSamples = Math.Max(1, (int)Math.Round(spec.RampMilliseconds * spec.SampleRate / 1000.0));
        _activeChannel = (int)spec.Channel;
    }

    private enum EnvelopeStage
    {
        Rising,
        Steady,
        Falling,
        Finished,
    }

    public ToneSpec Spec { get; }

    /// <summary>True once the stop ramp has completed; further reads return silence.</summary>
    public bool IsFinished => _stage == EnvelopeStage.Finished;

    public int RampSamples => _rampSamples;

    public static double DbfsToLinear(double dbfs) => Math.Pow(10.0, dbfs / 20.0);

    /// <summary>Begin the click-free stop ramp from the current envelope gain.</summary>
    public void RequestStop()
    {
        if (_stage is EnvelopeStage.Falling or EnvelopeStage.Finished)
        {
            return;
        }

        _releaseStartGain = CurrentEnvelopeGain();
        _stage = EnvelopeStage.Falling;
        _rampPosition = 0;
    }

    /// <summary>Immediate hard mute (fault path). Produces silence from the next sample.</summary>
    public void Kill() => _stage = EnvelopeStage.Finished;

    /// <summary>
    /// Fill <paramref name="frameCount"/> stereo frames (2 floats each) starting at <paramref name="offset"/>.
    /// </summary>
    public void Read(float[] buffer, int offset, int frameCount)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (offset < 0 || frameCount < 0 || offset + (frameCount * 2) > buffer.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(frameCount));
        }

        for (var i = 0; i < frameCount; i++)
        {
            var gain = NextEnvelopeGain();
            var sample = 0f;
            if (gain > 0)
            {
                sample = (float)(_peak * gain * Math.Sin(2.0 * Math.PI * _phase));
            }

            _phase += _phaseIncrement;
            if (_phase >= 1.0)
            {
                _phase -= 1.0;
            }

            var frame = offset + (i * 2);
            buffer[frame + _activeChannel] = sample;
            buffer[frame + (1 - _activeChannel)] = 0f;
        }
    }

    private static double RaisedCosine(double x) => 0.5 - (0.5 * Math.Cos(Math.PI * Math.Clamp(x, 0, 1)));

    private double CurrentEnvelopeGain() => _stage switch
    {
        EnvelopeStage.Rising => RaisedCosine((double)_rampPosition / _rampSamples),
        EnvelopeStage.Steady => 1.0,
        EnvelopeStage.Falling => _releaseStartGain * (1.0 - RaisedCosine((double)_rampPosition / _rampSamples)),
        _ => 0.0,
    };

    private double NextEnvelopeGain()
    {
        var gain = CurrentEnvelopeGain();
        switch (_stage)
        {
            case EnvelopeStage.Rising:
                if (++_rampPosition >= _rampSamples)
                {
                    _stage = EnvelopeStage.Steady;
                }

                break;
            case EnvelopeStage.Falling:
                if (++_rampPosition >= _rampSamples)
                {
                    _stage = EnvelopeStage.Finished;
                }

                break;
        }

        return gain;
    }
}
