using SoundFlow.Abstracts;

namespace GameMaster.Server.Ambiance.Audio;

/// <summary>Volume that glides to its target frame by frame, so changes are never heard as steps.</summary>
public sealed class GainModifier(int sampleRate, float initialGain) : SoundModifier
{
    // Target and speed change together: the audio thread reads one immutable object.
    private sealed record Ramp(float Target, float StepPerFrame);

    private volatile Ramp _ramp = new(initialGain, 0f);
    private float _gain = initialGain;

    public void GlideTo(float target, TimeSpan duration)
    {
        float frames = Math.Max(1f, (float)(duration.TotalSeconds * sampleRate));
        float distance = Math.Abs(target - Volatile.Read(ref _gain));
        _ramp = new Ramp(target, distance / frames);
    }

    public override void Process(Span<float> buffer, int channels)
    {
        Ramp ramp = _ramp;
        float gain = _gain;
        for (int i = 0; i + channels <= buffer.Length; i += channels)
        {
            if (gain < ramp.Target)
                gain = Math.Min(ramp.Target, gain + ramp.StepPerFrame);
            else if (gain > ramp.Target)
                gain = Math.Max(ramp.Target, gain - ramp.StepPerFrame);

            for (int channel = 0; channel < channels; channel++)
                buffer[i + channel] *= gain;
        }
        Volatile.Write(ref _gain, gain);
    }

    public override float ProcessSample(float sample, int channel) => sample * _gain;
}
