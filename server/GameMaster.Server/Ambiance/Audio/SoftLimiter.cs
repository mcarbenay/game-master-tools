using SoundFlow.Abstracts;

namespace GameMaster.Server.Ambiance.Audio;

/// <summary>Rounds off peaks when many sounds add up, instead of letting them clip harshly.</summary>
public sealed class SoftLimiter : SoundModifier
{
    private const float Knee = 0.8f;
    private const float Room = 1f - Knee;
    private long _blocks;

    /// <summary>Grows while the output is really asking for sound. A frozen value means a lost device.</summary>
    public long Blocks => Interlocked.Read(ref _blocks);

    public override void Process(Span<float> buffer, int channels)
    {
        Interlocked.Increment(ref _blocks);
        for (int i = 0; i < buffer.Length; i++)
            buffer[i] = Limit(buffer[i]);
    }

    public override float ProcessSample(float sample, int channel) => Limit(sample);

    public static float Limit(float sample)
    {
        float level = Math.Abs(sample);
        return level <= Knee
            ? sample
            : MathF.CopySign(Knee + Room * MathF.Tanh((level - Knee) / Room), sample);
    }
}
