using GameMaster.Server.Ambiance.Audio;
using GameMaster.Server.Characters;
using GameMaster.Server.Maps;
using GameMaster.Server.People;
using GameMaster.Server.Table;
using SkiaSharp;

namespace GameMaster.Server.Teams;

/// <summary>Adds, names and removes the pictures and the sounds of the teams.</summary>
public sealed class TeamMedias(TeamStore teams, AudioService audio, ILogger<TeamMedias> logger)
{
    public const int MaxSoundSeconds = 10;
    private const int MaxImageSide = 1600;
    private const int MaxPerOwner = 30;
    private const int MaxNameLength = 40;
    private const long MaxUpload = 25_000_000;

    /// <summary>The whole of it travels in one file, read in memory by a small machine.</summary>
    private const long MaxPerTeam = 40_000_000;

    /// <param name="characterId">Null for the team itself.</param>
    /// <param name="name">That of the file, which can be changed later.</param>
    public async Task AddAsync(string teamId, string? characterId, string name, Stream body, CancellationToken cancellation)
    {
        string upload = Path.GetTempFileName();
        try
        {
            await using (FileStream file = File.Create(upload))
            {
                byte[] buffer = new byte[64 * 1024];
                int count;
                while ((count = await body.ReadAsync(buffer, cancellation)) > 0)
                {
                    await file.WriteAsync(buffer.AsMemory(0, count), cancellation);
                    if (file.Length > MaxUpload)
                        throw new CampaignException(Texts.Say($"Ce fichier est trop gros ({MaxUpload / 1_000_000} Mo au plus)."));
                }
            }
            (MediaKind kind, byte[] content, float? seconds) = Convert(upload);
            string stored = TeamFiles.NameOf(content, kind == MediaKind.Image ? TeamFiles.ImageExtension : TeamFiles.SoundExtension);
            teams.Change(teamId, team =>
            {
                List<Media> medias = characterId is null
                    ? team.Medias
                    : (team.Characters.Find(one => one.Id == characterId) ?? throw TeamStore.NoCharacter()).Medias;
                if (medias.Count >= MaxPerOwner)
                    throw new CampaignException(Texts.Say($"Il y a déjà {MaxPerOwner} images et sons ici. Retires-en un d'abord."));
                if (teams.Files.Size(team) + content.Length > MaxPerTeam)
                    throw new CampaignException(Texts.Say($"Les images et les sons de l'équipe prennent trop de place. Retires-en d'abord."));
                teams.Files.Write(teamId, stored, content);
                medias.Add(new Media(Guid.NewGuid().ToString("N"), kind, FirstName(name), stored, seconds));
            });
        }
        finally
        {
            File.Delete(upload);
        }
    }

    /// <summary>Of one of their characters, whether a game is going on or not.</summary>
    public Task AddOwnAsync(Person player, string characterId, string name, Stream body, CancellationToken cancellation) =>
        AddAsync(
            teams.Read(all => all.Values.FirstOrDefault(team => team.Characters.Exists(one => one.Id == characterId && teams.Plays(player, one)))?.Id)
                ?? throw TeamStore.NoCharacter(),
            characterId, name, body, cancellation);

    /// <summary>The team that has this media, for itself or for a character.</summary>
    public string TeamOf(string mediaId) =>
        teams.Read(all => all.Values.FirstOrDefault(team => team.AllMedias.Any(media => media.Id == mediaId))?.Id) ?? throw Gone();

    /// <param name="player">Only touches their own characters. Null for the game master.</param>
    public void Rename(string teamId, string mediaId, string name, Person? player = null) => Change(teamId, mediaId, player, (_, medias, _, at) =>
        medias[at] = medias[at] with { Name = Clean(name) is { Length: > 0 and <= MaxNameLength } given
            ? given
            : throw new CampaignException(Texts.Say($"Donne un nom de {MaxNameLength} lettres au plus.")) });

    /// <inheritdoc cref="Rename"/>
    public void Remove(string teamId, string mediaId, Person? player = null) => Change(teamId, mediaId, player, (team, medias, _, at) =>
    {
        medias.RemoveAt(at);
        teams.Files.Sweep(team);
    });

    /// <inheritdoc cref="Rename"/>
    public void SetPortrait(string teamId, string mediaId, Person? player = null) => Change(teamId, mediaId, player, (_, medias, character, at) =>
    {
        if (character is null || medias[at].Kind != MediaKind.Image)
            throw Gone();
        character.Portrait = mediaId;
    });

    /// <param name="chosen">False goes back to the portrait.</param>
    /// <inheritdoc cref="Rename"/>
    public void SetPawn(string teamId, string mediaId, bool chosen, Person? player = null) => Change(teamId, mediaId, player, (_, medias, character, at) =>
    {
        if (character is null || medias[at].Kind != MediaKind.Image)
            throw Gone();
        character.Pawn = chosen ? mediaId : null;
    });

    /// <summary>Path of a sound that the team has, and whose it is: null for the team itself.</summary>
    public (string Path, Character? Owner) Sound(string teamId, string mediaId) => teams.Read(all =>
    {
        Team team = all.GetValueOrDefault(teamId) ?? throw TeamStore.Gone();
        (List<Media> medias, Character? owner, int at) = Locate(team, mediaId);
        return medias[at].Kind == MediaKind.Sound && teams.Files.Find(teamId, medias[at].File) is { } path ? (path, owner) : throw Gone();
    });

    private void Change(string teamId, string mediaId, Person? player, Action<Team, List<Media>, Character?, int> change) => teams.Change(teamId, team =>
    {
        (List<Media> medias, Character? owner, int at) = Locate(team, mediaId);
        if (player is not null && (owner is null || !teams.Plays(player, owner)))
            throw Gone();
        change(team, medias, owner, at);
    });

    public static (List<Media> Medias, Character? Owner, int At) Locate(Team team, string mediaId)
    {
        int at = team.Medias.FindIndex(media => media.Id == mediaId);
        if (at >= 0)
            return (team.Medias, null, at);
        foreach (Character character in team.Characters)
        {
            at = character.Medias.FindIndex(media => media.Id == mediaId);
            if (at >= 0)
                return (character.Medias, character, at);
        }
        throw Gone();
    }

    private static CampaignException Gone() => new(Texts.Say($"Cette image ou ce son n'est plus là."));

    /// <summary>Whatever a phone sends becomes something that every browser and the speakers can read.</summary>
    private (MediaKind Kind, byte[] Content, float? Seconds) Convert(string path)
    {
        using (SKImage? image = MapPicture.Load(path, MaxImageSide))
        {
            if (image is not null)
            {
                using SKData data = image.Encode(SKEncodedImageFormat.Webp, 82);
                return (MediaKind.Image, data.ToArray(), null);
            }
        }
        try
        {
            (byte[] wav, float seconds) = audio.ReadClip(path, MaxSoundSeconds);
            return (MediaKind.Sound, wav, seconds);
        }
        catch (Exception exception)
        {
            // The decoders each have their own way to refuse a file.
            logger.LogInformation("Fichier refusé : {Reason}", exception.Message);
            throw new CampaignException(Texts.Say($"Ce fichier n'est ni une image ni un son que la table sait lire."));
        }
    }

    private static string FirstName(string file)
    {
        string name = Clean(Path.GetFileNameWithoutExtension(file).Replace('_', ' '));
        return name.Length <= MaxNameLength ? name : name[..MaxNameLength].TrimEnd();
    }

    private static string Clean(string name) => string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
