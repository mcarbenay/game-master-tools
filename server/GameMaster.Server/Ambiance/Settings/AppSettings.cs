using GameMaster.Server.Ambiance.Library;
using GameMaster.Server.Ambiance.Lights;
using GameMaster.Server.Ambiance.Scenes;
using GameMaster.Server.Belote;
using GameMaster.Server.Extras;
using GameMaster.Server.Locks;
using GameMaster.Server.Maps;
using GameMaster.Server.People;
using GameMaster.Server.Horses;
using GameMaster.Server.Poker;
using GameMaster.Server.Table;
using GameMaster.Server.Tarot;
using GameMaster.Server.Yams;

namespace GameMaster.Server.Ambiance.Settings;

/// <summary>Everything the application remembers, stored in <c>reglages.json</c>.</summary>
public sealed class AppSettings
{
    /// <summary>Of every screen of the table: "fr" or "en".</summary>
    public string Language { get; set; } = Texts.French;

    public List<SoundFolder> Folders { get; set; } = [];

    /// <summary>Name of the chosen output, or null to follow the system default.</summary>
    public string? OutputName { get; set; }

    public BusVolumes Volumes { get; set; } = new();
    public bool LoopMusic { get; set; } = true;

    /// <summary>Choices made for individual sounds, by sound id.</summary>
    public Dictionary<string, SoundPreferences> Sounds { get; set; } = [];

    public List<Lamp> Lamps { get; set; } = [];

    /// <summary>From 0 to 1, over the power of each scene.</summary>
    public float LightBrightness { get; set; } = 1f;

    /// <summary>Scenes, in the order in which they were created.</summary>
    public List<Scene> Scenes { get; set; } = [];

    /// <summary>What is being played, or null when the table is free.</summary>
    public ActiveGame? Active { get; set; }

    /// <summary>The match being played, when <see cref="Active"/> says so.</summary>
    public YamsMatch? Yams { get; set; }

    /// <summary>Like the above. It holds the cards of everyone.</summary>
    public PokerMatch? Poker { get; set; }
    public BeloteMatch? Belote { get; set; }
    public TarotMatch? Tarot { get; set; }
    public HorseMatch? Horses { get; set; }

    /// <summary>Like the above, for a game of another application.</summary>
    public ExtraMatch? Extra { get; set; }

    /// <summary>The table plays this, and nothing else any more.</summary>
    public void Play(ActiveGame? game)
    {
        Active = game;
        Yams = null;
        Poker = null;
        Belote = null;
        Tarot = null;
        Horses = null;
        Extra = null;
    }

    /// <summary>The session launched last, by campaign id. Now kept by each team: only read once, to move it there.</summary>
    public Dictionary<string, string> LastSessions { get; set; } = [];

    /// <summary>What happened during the games, by campaign id. Moved like the above.</summary>
    public Dictionary<string, CampaignProgress> Progress { get; set; } = [];

    public List<Person> People { get; set; } = [];
    public List<Device> Devices { get; set; } = [];

    /// <summary>Asked each time the table starts. Null for a table that is open to all.</summary>
    public PinCode? TableCode { get; set; }

    /// <summary>Asked to see the private content, which stays hidden without one.</summary>
    public PinCode? PrivateCode { get; set; }

    /// <summary>The last change of each team that the workshop has received, by team id.</summary>
    public Dictionary<string, DateTimeOffset> SentTeams { get; set; } = [];

    /// <summary>Seconds that a player waits between two sounds of their character.</summary>
    public int VoiceCooldown { get; set; } = 30;

    /// <summary>Address of the workshop, where campaigns are prepared.</summary>
    public string? Workshop { get; set; }

    /// <summary>Games being written on another machine.</summary>
    public ExtraSource? ExtraSource { get; set; }
}

/// <summary>A folder scanned for sounds, on the machine or on a mounted network share.</summary>
public sealed class SoundFolder
{
    public string Path { get; set; } = "";

    /// <summary>Forces the category of the whole folder. Otherwise the first subfolder decides.</summary>
    public SoundCategory? Category { get; set; }

    /// <summary>Copies a file locally before playing it, so a network cut does not stop the sound.</summary>
    public bool CopyBeforePlaying { get; set; }
}

public sealed class SoundPreferences
{
    public SoundCategory? Category { get; set; }
    public float? Volume { get; set; }

    /// <summary>Always within reach on the game screen.</summary>
    public bool Favorite { get; set; }
}

public enum VolumeControl
{
    Master,
    Music,
    Ambience,
    Effects,

    /// <summary>The sounds of the characters, launched by the players.</summary>
    Voices,
}

public sealed record BusVolumes
{
    public float Master { get; init; } = 0.9f;
    public float Music { get; init; } = 0.9f;
    public float Ambience { get; init; } = 0.9f;
    public float Effects { get; init; } = 0.9f;
    public float Voices { get; init; } = 0.9f;

    public BusVolumes With(VolumeControl control, float value) => control switch
    {
        VolumeControl.Master => this with { Master = value },
        VolumeControl.Music => this with { Music = value },
        VolumeControl.Ambience => this with { Ambience = value },
        VolumeControl.Voices => this with { Voices = value },
        _ => this with { Effects = value },
    };
}
