using GameMaster.Server.Ambiance.Library;
using GameMaster.Server.Ambiance.Settings;
using SoundFlow.Abstracts;
using SoundFlow.Abstracts.Devices;
using SoundFlow.Components;
using SoundFlow.Structs;

namespace GameMaster.Server.Ambiance.Audio;

/// <summary>
/// The mix heard in one place: three buses, a master volume and an output.
/// There is a single zone today. Speakers behind the players would be a second instance.
/// </summary>
public sealed class ZoneMixer
{
    /// <summary>SoundFlow's centred pan lowers each stage by 3 dB. This brings it back to neutral.</summary>
    public const float UnityVolume = 1.41421356f;

    private static readonly TimeSpan VolumeGlide = TimeSpan.FromMilliseconds(80);

    private readonly Mixer _root;
    private readonly GainModifier _master;
    private readonly SoftLimiter _limiter = new();
    private readonly Dictionary<SoundCategory, (Mixer Mixer, GainModifier Gain)> _buses = [];

    public ZoneMixer(AudioEngine engine, AudioFormat format, BusVolumes volumes)
    {
        _root = new Mixer(engine, format) { Volume = UnityVolume };
        _master = new GainModifier(format.SampleRate, Loudness.ToGain(volumes.Master));
        _root.AddModifier(_master);
        _root.AddModifier(_limiter);

        foreach (SoundCategory category in Enum.GetValues<SoundCategory>())
        {
            Mixer mixer = new(engine, format) { Volume = UnityVolume };
            GainModifier gain = new(format.SampleRate, Loudness.ToGain(VolumeOf(volumes, category)));
            mixer.AddModifier(gain);
            _root.AddComponent(mixer);
            _buses[category] = (mixer, gain);
        }
    }

    public long BlocksPlayed => _limiter.Blocks;

    public Mixer Bus(SoundCategory category) => _buses[category].Mixer;

    public void SetVolumes(BusVolumes volumes)
    {
        _master.GlideTo(Loudness.ToGain(volumes.Master), VolumeGlide);
        foreach ((SoundCategory category, (_, GainModifier gain)) in _buses)
            gain.GlideTo(Loudness.ToGain(VolumeOf(volumes, category)), VolumeGlide);
    }

    public void AttachTo(AudioPlaybackDevice device)
    {
        device.MasterMixer.Volume = UnityVolume;
        device.MasterMixer.AddComponent(_root);
    }

    public void DetachFrom(AudioPlaybackDevice device) => device.MasterMixer.RemoveComponent(_root);

    private static float VolumeOf(BusVolumes volumes, SoundCategory category) => category switch
    {
        SoundCategory.Music => volumes.Music,
        SoundCategory.Ambience => volumes.Ambience,
        _ => volumes.Effects,
    };
}
