namespace GameMaster.Server.Ambiance.Lights;

/// <summary>What a light is for. Kept by lamp, so that a new role does not ask to set everything again.</summary>
public enum LightRole
{
    /// <summary>It shows the light of the scene.</summary>
    Ambiance,
}

/// <param name="Segment">Number of a segment in WLED, or null for the whole lamp.</param>
public sealed record LampUse(int? Segment, LightRole Role);

/// <summary>A WLED controller of the table, as kept in the settings.</summary>
/// <param name="Id">Its MAC address: the router may give it another IP address.</param>
/// <param name="Address">A name or an IP address, with a port when it is not 80.</param>
/// <param name="Uses">The whole lamp, or some of its segments. The table never touches the others.</param>
/// <param name="Before">Its state before the game, in the JSON of WLED, to give it back at the end.</param>
public sealed record Lamp(string Id, string Name, string Address, IReadOnlyList<LampUse> Uses, string? Before = null, DateTimeOffset? BeforeAt = null);

/// <param name="Name">Empty when it has none in WLED.</param>
/// <param name="Start">Number of its first LED.</param>
/// <param name="Stop">Number after its last LED.</param>
public sealed record LampSegment(int Id, string Name, int Start, int Stop);

/// <param name="Reachable">False when it is unplugged, or out of reach of the Wi-Fi.</param>
/// <param name="Segments">As it told them last.</param>
public sealed record LampState(
    string Id, string Name, string Address, bool Reachable, IReadOnlyList<LampUse> Uses, IReadOnlyList<LampSegment> Segments);

/// <summary>A lamp of the house that the table does not use.</summary>
public sealed record FoundLamp(string Name, string Address);

/// <summary>For the game master.</summary>
/// <param name="Light">The one of the scene, or null when no scene has changed it.</param>
/// <param name="On">False when the game master has switched the lamps off.</param>
/// <param name="Brightness">From 0 to 1, for every scene.</param>
public sealed record LightsState(IReadOnlyList<LampState> Lamps, SceneLight? Light, bool On, float Brightness);

/// <summary>What the lamps must show now.</summary>
public sealed record LightOrder(bool Playing, SceneLight? Light, bool On, float Brightness);
