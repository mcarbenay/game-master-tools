using System.Text.Json;
using System.Text.RegularExpressions;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Characters;
using GameMaster.Server.Table;
using Viginti.Rules;

namespace GameMaster.Server.Extras;

/// <summary>What games.json says: games made by another application, which only knows their rules and their pages.</summary>
/// <param name="Run">The program to start, at the root of the package.</param>
public sealed partial record ExtraManifest(int Format, string Id, LocalText Name, string? Version, string Run, List<ExtraGame> Games)
{
    public const string FileName = "games.json";
    private const int KnownFormat = 1;
    private const int MostPlayers = 20;

    /// <summary>Refuses whatever the table would not know how to start or to show.</summary>
    public static ExtraManifest Read(string json)
    {
        ExtraManifest? manifest;
        try
        {
            manifest = JsonSerializer.Deserialize<ExtraManifest>(json, AppJson.File);
        }
        catch (JsonException)
        {
            manifest = null;
        }
        if (manifest?.Format > KnownFormat)
            throw new CampaignException(Texts.Say($"Ce fichier vient d'une version plus récente de Viginti. Mets la table à jour, puis réessaie."));
        return manifest?.Valid() == true ? manifest : throw Unreadable();
    }

    public static CampaignException Unreadable() => new(Texts.Say($"Ce fichier ne contient pas de jeux, ou il est abîmé."));

    public ExtraGame? Find(string gameId) => Games.FirstOrDefault(game => game.Id == gameId);

    private bool Valid() => Format == KnownFormat
        && IsIdentifier(Id) && IsNamed(Name) && Run is not null && FileNames().IsMatch(Run)
        && Games is { Count: > 0 } && Games.All(Valid) && Games.DistinctBy(game => game.Id).Count() == Games.Count;

    private static bool Valid(ExtraGame game) => IsIdentifier(game.Id) && IsNamed(game.Name)
        && game.MinPlayers >= 1 && game.MaxPlayers >= game.MinPlayers && game.MaxPlayers <= MostPlayers
        && game.Page is not null && IsFile(game.Page)
        && IsFile(game.Thumbnail) && IsFile(game.Image) && IsFile(game.Description?.Fr) && IsFile(game.Description?.En)
        && game.MinAge is null or (>= 0 and <= 99)
        && (game.Options ?? []).All(option => option.Id is { Length: > 0 } && IsNamed(option.Name)
            && option.Choices is { Count: > 0 } && option.Choices.All(choice => choice.Value is not null && IsNamed(choice.Name)));

    /// <summary>A path inside the package, or nothing.</summary>
    private static bool IsFile(string? path) => path is null || path.Split('/').All(part => FileNames().IsMatch(part));

    private static bool IsNamed(LocalText? name) => name is { Fr.Length: > 0, En.Length: > 0 };
    private static bool IsIdentifier(string? id) => id is not null && Identifiers().IsMatch(id);

    [GeneratedRegex(@"\A[a-z0-9][a-z0-9-]{0,39}\z")]
    private static partial Regex Identifiers();

    /// <summary>Never "..", nor a hidden file.</summary>
    [GeneratedRegex(@"\A[A-Za-z0-9_][A-Za-z0-9_.-]*\z")]
    private static partial Regex FileNames();
}

/// <param name="Page">Under the pages/ of the game server. The same one for the phones and for the common screen.</param>
/// <param name="Note">A word to whoever prepares the match.</param>
/// <param name="Thumbnail">A file of the package, like those that follow: its small picture, in a list.</param>
/// <param name="Image">Its wide picture.</param>
/// <param name="Description">One text in Markdown for each language.</param>
/// <param name="Category">One of those the table knows. Any other is shown among the rest.</param>
/// <param name="Private">Hidden until the code of the private content is given.</param>
public sealed record ExtraGame(
    string Id, LocalText Name, int MinPlayers, int MaxPlayers, string Page, LocalText? Note = null, List<ExtraOption>? Options = null,
    string? Thumbnail = null, string? Image = null, LocalText? Description = null, int? MinAge = null, string? Category = null, bool Private = false)
{
    /// <summary>One known value for each option, whatever was asked for.</summary>
    public Dictionary<string, string> Complete(IReadOnlyDictionary<string, string> chosen) => (Options ?? []).ToDictionary(
        option => option.Id,
        option => chosen.TryGetValue(option.Id, out string? value) && option.Choices.Any(choice => choice.Value == value)
            ? value
            : option.Start);
}

/// <param name="Default">Null for the first choice.</param>
public sealed record ExtraOption(string Id, LocalText Name, List<ExtraChoice> Choices, string? Default = null)
{
    public string Start => Choices.FirstOrDefault(choice => choice.Value == Default)?.Value ?? Choices[0].Value;
}

public sealed record ExtraChoice(string Value, LocalText Name);
