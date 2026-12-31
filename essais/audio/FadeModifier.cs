using SoundFlow.Abstracts;

namespace EssaiAudio;

/// <summary>
/// Fondu de volume calculé échantillon par échantillon, donc sans « marches » audibles.
/// </summary>
internal sealed class FadeModifier(int sampleRate, float initialGain) : SoundModifier
{
    // La cible et la vitesse changent ensemble : l'audio lit un seul objet immuable.
    private sealed record Ramp(float Target, float StepPerFrame);

    private volatile Ramp _ramp = new(initialGain, 0f);
    private float _gain = initialGain;

    public void FadeTo(float target, TimeSpan duration)
    {
        float frames = Math.Max(1f, (float)(duration.TotalSeconds * sampleRate));
        _ramp = new Ramp(target, 1f / frames);
    }

    public override void Process(Span<float> buffer, int channels)
    {
        Ramp ramp = _ramp;
        for (int i = 0; i + channels <= buffer.Length; i += channels)
        {
            if (_gain < ramp.Target)
                _gain = Math.Min(ramp.Target, _gain + ramp.StepPerFrame);
            else if (_gain > ramp.Target)
                _gain = Math.Max(ramp.Target, _gain - ramp.StepPerFrame);

            for (int channel = 0; channel < channels; channel++)
                buffer[i + channel] *= _gain;
        }
    }

    public override float ProcessSample(float sample, int channel) => sample * _gain;
}
