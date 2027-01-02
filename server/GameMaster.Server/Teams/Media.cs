using GameMaster.Server.Characters;

namespace GameMaster.Server.Teams;

public enum MediaKind
{
    Image,
    Sound,
}

/// <summary>A picture or a sound of a team, or of one of its characters.</summary>
/// <param name="File">Its name in the folder of the team, made from its content.</param>
/// <param name="Seconds">Length of a sound.</param>
public sealed record Media(string Id, MediaKind Kind, string Name, string File, float? Seconds = null);

/// <summary>A media as the screens receive it.</summary>
/// <param name="Portrait">Whether it stands for the character.</param>
/// <param name="Pawn">Whether it was chosen for the maps, where the portrait is used otherwise.</param>
public sealed record ShownMedia(string Id, MediaKind Kind, string Name, string Address, float? Seconds, bool Portrait, bool Pawn = false)
{
    public static IReadOnlyList<ShownMedia> Of(Team team) => [.. team.Medias.Select(media => Show(team, media, false))];

    public static IReadOnlyList<ShownMedia> Of(Team team, Character character)
    {
        string? portrait = character.PortraitMedia?.Id;
        return [.. character.Medias.Select(media => Show(team, media, media.Id == portrait) with { Pawn = media.Id == character.Pawn })];
    }

    public static string AddressOf(Team team, Media media) => $"{MediaEndpoints.Path}/{team.Id}/{media.File}";

    private static ShownMedia Show(Team team, Media media, bool portrait) =>
        new(media.Id, media.Kind, media.Name, AddressOf(team, media), media.Seconds, portrait);
}
