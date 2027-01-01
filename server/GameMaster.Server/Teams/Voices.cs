using GameMaster.Server.Ambiance.Audio;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Characters;
using GameMaster.Server.People;
using GameMaster.Server.Table;

namespace GameMaster.Server.Teams;

/// <summary>For the game master.</summary>
/// <param name="Cooldown">Seconds between two sounds of the same player.</param>
/// <param name="Muted">Whether every player is.</param>
/// <param name="MutedPlayers">Person ids.</param>
public sealed record VoicesState(int Cooldown, bool Muted, IReadOnlyList<string> MutedPlayers);

/// <summary>For a player.</summary>
/// <param name="Wait">Seconds before the next sound. Phones do not all have the right time.</param>
public sealed record PlayerVoices(bool Muted, int Wait);

/// <summary>The sounds that the players launch from their phones: who may, and when.</summary>
public sealed class Voices(SettingsStore settings, TeamStore teams, TeamMedias medias, AudioService audio, TimeProvider clock)
{
    private const int MaxCooldown = 600;

    private readonly Lock _lock = new();
    private readonly Dictionary<string, DateTimeOffset> _last = [];
    private readonly HashSet<string> _muted = [];
    private bool _allMuted;
    private (string MediaId, string PersonId)? _playing;

    public event Action? Changed;

    public VoicesState State
    {
        get
        {
            lock (_lock)
                return new VoicesState(Cooldown, _allMuted, [.. _muted]);
        }
    }

    private int Cooldown => settings.Read(s => s.VoiceCooldown);

    private string TeamId => settings.Read(s => s.Active)?.TeamId ?? throw new CampaignException(Texts.Say($"Aucune équipe ne joue en ce moment."));

    public PlayerVoices For(Person player)
    {
        lock (_lock)
            return new PlayerVoices(_allMuted || _muted.Contains(player.Id), WaitOf(player));
    }

    /// <summary>A sound of the team or of their own character, out loud for the whole table.</summary>
    public void Play(Person player, string mediaId)
    {
        string teamId = TeamId;
        (string path, Character? owner) = medias.Sound(teamId, mediaId);
        if (owner is not null && !teams.Plays(player, owner))
            throw new CampaignException(Texts.Say($"Ce son est à un autre personnage."));
        lock (_lock)
        {
            if (_allMuted || _muted.Contains(player.Id))
                throw new CampaignException(Texts.Say($"Le MJ a coupé les sons."));
            if (WaitOf(player) is > 0 and int wait)
                throw new CampaignException(Texts.Say($"Encore {wait} s avant le prochain son."));
            if (!audio.PlayVoice(mediaId, path, replace: false))
                throw new CampaignException(Texts.Say($"Un autre son est en cours. Attends qu'il finisse."));
            _last[player.Id] = clock.GetUtcNow();
            _playing = (mediaId, player.Id);
        }
        Changed?.Invoke();
    }

    /// <summary>The game master never waits.</summary>
    public void Play(string teamId, string mediaId)
    {
        string path = medias.Sound(teamId, mediaId).Path;
        lock (_lock)
        {
            audio.PlayVoice(mediaId, path, replace: true);
            _playing = null;
        }
    }

    /// <summary>Cuts the sound of these players at once, and those to come, until it is undone.</summary>
    /// <param name="personIds">Null for everyone.</param>
    public void Mute(IReadOnlyList<string>? personIds, bool muted)
    {
        lock (_lock)
        {
            if (personIds is null)
                _allMuted = muted;
            else if (muted)
                _muted.UnionWith(personIds);
            else
                _muted.ExceptWith(personIds);
            if (muted && _playing is { } playing && audio.State.Voice == playing.MediaId && (personIds is null || personIds.Contains(playing.PersonId)))
                audio.StopVoice();
        }
        Changed?.Invoke();
    }

    public void SetCooldown(int seconds)
    {
        settings.Update(s => s.VoiceCooldown = Math.Clamp(seconds, 0, MaxCooldown));
        Changed?.Invoke();
    }

    /// <summary>Another game begins: everyone has their voice back.</summary>
    public void Reset()
    {
        lock (_lock)
        {
            _last.Clear();
            _muted.Clear();
            _allMuted = false;
        }
    }

    private int WaitOf(Person player) => _last.TryGetValue(player.Id, out DateTimeOffset last)
        ? Math.Max(0, (int)Math.Ceiling(Cooldown - (clock.GetUtcNow() - last).TotalSeconds))
        : 0;
}
