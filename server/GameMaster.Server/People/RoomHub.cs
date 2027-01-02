using System.Text.Json;
using GameMaster.Server.Belote;
using GameMaster.Server.Characters;
using GameMaster.Server.Extras;
using GameMaster.Server.Horses;
using GameMaster.Server.Locks;
using GameMaster.Server.Maps;
using GameMaster.Server.Poker;
using GameMaster.Server.Table;
using GameMaster.Server.Tarot;
using GameMaster.Server.Teams;
using GameMaster.Server.Tricks;
using GameMaster.Server.Yams;
using Microsoft.AspNetCore.SignalR;
using Viginti.Rules;

namespace GameMaster.Server.People;

/// <summary>What the game master chose to show on the common screen during a game.</summary>
public enum ScreenMode
{
    Scene,
    Map,
    Join,
    Black,
}

/// <summary>What any screen of the house may know, without an account.</summary>
/// <param name="Version">Of the application: a page made by another version must reload.</param>
/// <param name="Locked">The table waits for its code, and says nothing else.</param>
/// <param name="Playing">The campaign being played, an empty text without a campaign, or null when the table is free.</param>
/// <param name="Scene">The scene shown to everyone, once the first one has started.</param>
/// <param name="Map">Null unless the screen shows it. Then, only what the game master has revealed.</param>
/// <param name="Pictures">Cards laid on the scene or on the map, the oldest first.</param>
/// <param name="Timer">Null unless one is running and meant for the players.</param>
/// <param name="Counters">Only those meant for the players.</param>
/// <param name="JoinAddress">What the QR code contains.</param>
/// <param name="Present">Names of those whose screen is on.</param>
/// <param name="Rolls">The last ones, the latest first, without those of the game master.</param>
/// <param name="Yams">The match, or null when the table plays something else.</param>
/// <param name="Poker">Like the above, without any hidden card. So are the next ones.</param>
/// <param name="Extra">A game of another application, without what only its players may see.</param>
public sealed record RoomState(
    string Version,
    string Language,
    bool NeedsGameMaster,
    bool Locked,
    string? Playing,
    ScreenMode Screen,
    ShownScene? Scene,
    ShownMap? Map,
    IReadOnlyList<ShownPicture> Pictures,
    TimerState? Timer,
    IReadOnlyList<ShownCounter> Counters,
    string JoinAddress,
    IReadOnlyList<string> Present,
    IReadOnlyList<PublicRoll> Rolls,
    YamsState? Yams,
    PokerState? Poker,
    BeloteState? Belote,
    TarotState? Tarot,
    HorseState? Horses,
    ExtraState? Extra);

/// <param name="Image">Address of its picture, or null.</param>
public sealed record ShownScene(string Title, string? Image);

/// <param name="Title">Name of the character, of the team or of the entry. Empty when the players do not know it.</param>
/// <param name="Focused">Large, in the middle of the screen. One at most.</param>
public sealed record ShownPicture(string Id, string Title, string Image, bool Focused);

public sealed record ShownCounter(string Id, string Name, int Value);

/// <summary>Laid on the map for a moment. Measures go from 0 to 1 across it.</summary>
public sealed record MapMarks(MapMeasure? Measure = null, MapPoint? Pointer = null)
{
    public static readonly MapMarks None = new();
}

public enum MeasureKind
{
    Ruler,
    Circle,
    Cone,
    Line,
}

/// <param name="From">The start of the ruler, of the cone or of the line, or the middle of the circle.</param>
public sealed record MapMeasure(MeasureKind Kind, MapPoint From, MapPoint To);

public interface IRoomClient
{
    Task Room(RoomState state);

    /// <summary>What the game master shows on the map with a finger.</summary>
    Task Marks(MapMarks marks);

    /// <summary>To each device, the sheet of whoever holds it.</summary>
    Task Sheet(SheetState sheet);

    /// <summary>To each device, the poker cards of whoever holds it.</summary>
    Task Cards(OwnCards? cards);

    /// <summary>The same, for the games of tricks.</summary>
    Task Hand(OwnHand? hand);

    /// <summary>To each device, what its holder alone may see of a game of another application.</summary>
    Task Extra(ExtraView? view);
}

/// <summary>Live link of the common screen and of the players.</summary>
public sealed class RoomHub(Room room, CharacterTable characters, TeamStore teams, TeamMedias medias, Voices voices, Journal journal, YamsTable yams, PokerTable poker, BeloteTable belote, TarotTable tarot, HorseTable horses, ExtraTable extra, TableLocks locks) : Hub<IRoomClient>
{
    public const string Path = "/room/live";

    public override async Task OnConnectedAsync()
    {
        HttpContext http = Context.GetHttpContext()!;
        room.Enter(Context.ConnectionId, http.Person()?.Id, http.Connection.LocalPort);
        await Clients.Caller.Room(room.State);
        await Clients.Caller.Marks(room.Marks);
        if (locks.Closed)
            return;
        await Clients.Caller.Sheet(characters.SheetFor(http.Person()));
        await Clients.Caller.Cards(poker.CardsOf(http.Person()));
        await Clients.Caller.Hand(room.HandOf(http.Person()));
        await Clients.Caller.Extra(extra.ViewOf(http.Person()));
        await room.SendAsync();
    }

    public void RenameCharacter(string name) => Explain(() => teams.RenameCharacter(characters.CharacterOf(Me), name));
    /// <returns>Its id, to add its pictures and its sounds.</returns>
    public string CreateCharacter(string name)
    {
        string id = "";
        Explain(() => id = characters.Create(Me, name));
        return id;
    }

    public void PlayCharacter(string characterId) => Explain(() => characters.Play(Me, characterId));
    public void SetTrait(string traitId, int value) => Explain(() => characters.SetTrait(characters.CharacterOf(Me), traitId, value));
    public void SetGauge(string gaugeId, GaugeState state) => Explain(() => characters.SetGauge(characters.CharacterOf(Me), gaugeId, state));
    public void SetKind(string kindId) => Explain(() => characters.SetKind(characters.CharacterOf(Me), kindId));
    public void TakeDamage(string damageId, int value) => Explain(() => characters.TakeDamage(characters.CharacterOf(Me), damageId, value));

    /// <summary>Only for someone who plays in this team.</summary>
    public void ChangeTeamGauge(string gaugeId, int change) => Explain(() =>
    {
        _ = characters.CharacterOf(Me);
        characters.ChangeTeamGauge(gaugeId, change);
    });

    public void SetEntry(string listId, SheetEntry entry) => Explain(() => characters.SetEntry(characters.CharacterOf(Me), listId, entry));
    public void RemoveEntry(string listId, string entryId) => Explain(() => characters.RemoveEntry(characters.CharacterOf(Me), listId, entryId));
    public void WriteNote(string text) => Explain(() => journal.Note(Me, text, secret: false));
    public void ChangeNote(string lineId, string text) => Explain(() => journal.ChangeNote(Me, lineId, text));
    public void RemoveNote(string lineId) => Explain(() => journal.RemoveNote(Me, lineId));

    public void PlaySound(string mediaId) => Explain(() => voices.Play(Me, mediaId));
    public void RenameMedia(string mediaId, string name) => Explain(() => medias.Rename(medias.TeamOf(mediaId), mediaId, name, Me));
    public void RemoveMedia(string mediaId) => Explain(() => medias.Remove(medias.TeamOf(mediaId), mediaId, Me));
    public void SetPortrait(string mediaId) => Explain(() => medias.SetPortrait(medias.TeamOf(mediaId), mediaId, Me));

    public void SetPawn(string mediaId, bool chosen) => Explain(() => medias.SetPawn(medias.TeamOf(mediaId), mediaId, chosen, Me));

    /// <summary>The values that go together, each time a choice changes before the throw.</summary>
    public Prepared PrepareRoll(RollRequest request)
    {
        Prepared? prepared = null;
        Explain(() => prepared = characters.Prepare(Me, request));
        return prepared!;
    }

    public RollAnswer Roll(RollRequest request)
    {
        RollAnswer? answer = null;
        Explain(() => answer = characters.Roll(Me, request));
        return answer!;
    }

    public void ThrowYams(int step) => Explain(() => yams.Throw(Anyone, step));
    public void TypeYams(int step, int[] dice) => Explain(() => yams.Type(Anyone, step, dice));
    public void HoldYams(int step, int rank, bool held) => Explain(() => yams.Hold(Anyone, step, rank, held));
    public void ScoreYams(int step, YamsBox box) => Explain(() => yams.Score(Anyone, step, box));
    public void PlayYamsAgain(int step) => Explain(() => yams.PlayAgain(Anyone, step));

    public void FoldPoker(int step) => Explain(() => poker.Fold(Anyone, step));
    public void CallPoker(int step) => Explain(() => poker.Call(Anyone, step));
    public void RaisePoker(int step, int to) => Explain(() => poker.Raise(Anyone, step, to));
    public void SkipPoker(int step) => Explain(() => poker.Skip(Anyone, step));
    public void ShowPoker(int step) => Explain(() => poker.Show(Anyone, step));
    public void DealPoker(int step) => Explain(() => poker.NextHand(Anyone, step));
    public void PlayPokerAgain(int step) => Explain(() => poker.PlayAgain(Anyone, step));

    public void PassBelote(int step) => Explain(() => belote.Pass(Anyone, step));
    public void TakeBelote(int step, string trump) => Explain(() => belote.Take(Anyone, step, trump));
    public void PlayBelote(int step, string card) => Explain(() => belote.Play(Anyone, step, card));
    public void SkipBelote(int step) => Explain(() => belote.Skip(Anyone, step));
    public void DealBelote(int step) => Explain(() => belote.Next(Anyone, step));

    public void BidTarot(int step, TarotBid bid) => Explain(() => tarot.Speak(Anyone, step, bid));
    public void CallTarot(int step, string card) => Explain(() => tarot.Call(Anyone, step, card));
    public void PutAsideTarot(int step, string[] cards, bool slam) => Explain(() => tarot.PutAside(Anyone, step, cards, slam));
    public void PlayTarot(int step, string card, bool handful) => Explain(() => tarot.Play(Anyone, step, card, handful));
    public void SkipTarot(int step) => Explain(() => tarot.Skip(Anyone, step));
    public void DealTarot(int step) => Explain(() => tarot.Next(Anyone, step));

    public void ThrowHorses(int step, int? face) => Explain(() => horses.Throw(Anyone, step, face));
    public void MoveHorse(int step, int horse) => Explain(() => horses.Move(Anyone, step, horse));
    public void PlayHorsesAgain(int step) => Explain(() => horses.PlayAgain(Anyone, step));

    /// <returns>Always true: a command that answers nothing looks like a refusal to the page.</returns>
    public async Task<bool> PlayExtra(string matchId, JsonElement move)
    {
        try
        {
            await extra.PlayAsync(Anyone, matchId, move);
            return true;
        }
        catch (CampaignException refusal)
        {
            throw new HubException(refusal.Message);
        }
    }

    /// <summary>At a board game, the game master is a player like the others.</summary>
    private Person Anyone => Context.GetHttpContext()!.Person()
        ?? throw new CampaignException(Texts.Say($"Cette personne n'est plus sur la table."));

    /// <summary>Everyone only touches their own sheet and their own notes.</summary>
    private Person Me => Context.GetHttpContext()!.Person() is { GameMaster: false } person
        ? person
        : throw new CampaignException(Texts.Say($"Cet appareil n'a pas de fiche."));

    /// <summary>SignalR hides exceptions from clients, except this type.</summary>
    private static void Explain(Action action)
    {
        try
        {
            action();
        }
        catch (Exception refusal) when (refusal is CampaignException or ArgumentException)
        {
            throw new HubException(refusal.Message);
        }
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        room.Leave(Context.ConnectionId);
        return room.SendAsync();
    }
}
