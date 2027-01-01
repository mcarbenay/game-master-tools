using GameMaster.Server.Ambiance.Settings;
using SoundFlow.Abstracts;
using SoundFlow.Abstracts.Devices;
using SoundFlow.Components;
using SoundFlow.Structs;

namespace GameMaster.Server.Ambiance.Audio;

/// <summary>
/// The mix heard in one place: four buses, a master volume and an output.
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
    private readonly Dictionary<VolumeControl, (Mixer Mixer, GainModifier Gain)> _buses = [];

    public ZoneMixer(AudioEngine engine, AudioFormat format, BusVolumes volumes)
    {
        _root = new Mixer(engine, format) { Volume = UnityVolume };
        _master = new GainModifier(format.SampleRate, Loudness.ToGain(volumes.Master));
        _root.AddModifier(_master);
        _root.AddModifier(_limiter);

        foreach (VolumeControl bus in Enum.GetValues<VolumeControl>().Where(bus => bus != VolumeControl.Master))
        {
            Mixer mixer = new(engine, format) { Volume = UnityVolume };
            GainModifier gain = new(format.SampleRate, Loudness.ToGain(VolumeOf(volumes, bus)));
            mixer.AddModifier(gain);
            _root.AddComponent(mixer);
            _buses[bus] = (mixer, gain);
        }
    }

    public long BlocksPlayed => _limiter.Blocks;

    public Mixer Bus(VolumeControl bus) => _buses[bus].Mixer;

    public void SetVolumes(BusVolumes volumes)
    {
        _master.GlideTo(Loudness.ToGain(volumes.Master), VolumeGlide);
        foreach ((VolumeControl bus, (_, GainModifier gain)) in _buses)
            gain.GlideTo(Loudness.ToGain(VolumeOf(volumes, bus)), VolumeGlide);
    }

    public void AttachTo(AudioPlaybackDevice device)
    {
        device.MasterMixer.Volume = UnityVolume;
        device.MasterMixer.AddComponent(_root);
    }

    public void DetachFrom(AudioPlaybackDevice device) => device.MasterMixer.RemoveComponent(_root);

    private static float VolumeOf(BusVolumes volumes, VolumeControl bus) => bus switch
    {
        VolumeControl.Music => volumes.Music,
        VolumeControl.Ambience => volumes.Ambience,
        VolumeControl.Voices => volumes.Voices,
        _ => volumes.Effects,
    };
}
