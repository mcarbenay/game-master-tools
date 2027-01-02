using System.ComponentModel;
using System.Text;
using System.Text.Json;
using Atelier.Server.Campaigns;
using Atelier.Server.Data;
using Atelier.Server.Systems;
using Atelier.Server.Teams;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using MongoDB.Driver;
using Viginti.Rules;

namespace Atelier.Server.Assistant;

[McpServerToolType]
public sealed class ReadingTools(AtelierDatabase database, SystemCatalog systems)
{
    private const int MaxFound = 40;
    private const int AroundMatch = 120;

    [McpServerTool(Name = "list_campaigns", ReadOnly = true, OpenWorld = false)]
    [Description("Lists the campaigns, with their id and their game. Start here.")]
    public async Task<string> ListCampaignsAsync(CancellationToken cancellation)
    {
        List<Campaign> campaigns = await database.Campaigns.ListAsync(Builders<Campaign>.Filter.Empty, cancellation);
        return campaigns.Count == 0
            ? "There is no campaign yet. The game master creates them in the workshop."
            : string.Join('\n', campaigns.Select(DocumentText.Of));
    }

    [McpServerTool(Name = "read_campaign", ReadOnly = true, OpenWorld = false)]
    [Description("Reads a whole campaign, secrets included: presentation, lore entries, sessions with their scenes, generic steps, ambiances, maps and their items. Long campaigns come in pages.")]
    public async Task<string> ReadCampaignAsync(string campaignId, [Description("From 1.")] int page = 1, CancellationToken cancellation = default) =>
        DocumentText.Page((await ContentAsync(campaignId, cancellation)).Blocks().Select(one => one.Block), page);

    [McpServerTool(Name = "search_campaign", ReadOnly = true, OpenWorld = false)]
    [Description("Finds the documents of a campaign that contain all the given words, whatever the accents and the capitals. Returns ids and extracts.")]
    public async Task<string> SearchAsync(string campaignId, string words, CancellationToken cancellation)
    {
        string[] wanted = DocumentText.Plain(words).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (wanted.Length == 0)
            throw new McpException("Give at least one word.");
        StringBuilder found = new();
        int count = 0;
        foreach ((string id, string name, string block) in (await ContentAsync(campaignId, cancellation)).Blocks())
        {
            string text = DocumentText.Searchable(block);
            if (!wanted.All(word => text.Contains(word, StringComparison.Ordinal)))
                continue;
            if (++count > MaxFound)
                continue;
            int at = text.LastIndexOf(wanted[0], StringComparison.Ordinal);
            int from = Math.Max(0, at - AroundMatch);
            string extract = text[from..Math.Min(text.Length, at + AroundMatch)].ReplaceLineEndings(" ");
            found.Append($"- {name} (id {id}): …{extract}…\n");
        }
        return count == 0 ? "Nothing found." : $"{count} found{(count > MaxFound ? $", the first {MaxFound} shown" : "")}.\n{found}";
    }

    [McpServerTool(Name = "read_documents", ReadOnly = true, OpenWorld = false)]
    [Description("Reads some documents of a campaign in full: lore entries, sessions, scenes, ambiances, maps or items, by id.")]
    public async Task<string> ReadDocumentsAsync(string campaignId, string[] ids, CancellationToken cancellation)
    {
        Dictionary<string, string> blocks = (await ContentAsync(campaignId, cancellation)).Blocks().ToDictionary(one => one.Id, one => one.Block);
        return string.Join('\n', ids.Distinct().Select(id => blocks.GetValueOrDefault(id, $"No document has the id {id} in this campaign.")));
    }

    [McpServerTool(Name = "read_game_system", ReadOnly = true, OpenWorld = false)]
    [Description("Reads the rules that Viginti knows for the game of a campaign: characteristics, gauges, dice and rolls, as JSON.")]
    public async Task<string> ReadGameSystemAsync(string campaignId, CancellationToken cancellation)
    {
        Campaign campaign = await database.Campaigns.FindAsync(campaignId, cancellation) ?? throw UnknownCampaign();
        return await systems.FindAsync(campaign.Game, cancellation) is { } pack
            ? PackFile.Write(pack)
            : "This campaign is played without a game system.";
    }

    [McpServerTool(Name = "read_play_journal", ReadOnly = true, OpenWorld = false)]
    [Description("Reads what the teams did in a campaign at the table: characters, scenes played, rolls, notes. Lines marked secret are for the game master only. Long journals come in pages.")]
    public async Task<string> ReadJournalAsync(string campaignId, [Description("From 1.")] int page = 1, CancellationToken cancellation = default)
    {
        if (!await database.Campaigns.ExistsAsync(campaignId, cancellation))
            throw UnknownCampaign();
        List<StoredTeam> teams = await database.Teams.Find(team => team.Campaigns.Contains(campaignId)).ToListAsync(cancellation);
        return teams.Count == 0
            ? "No team has played this campaign yet."
            : DocumentText.Page(teams.SelectMany(team => JournalText.Of(team, campaignId)), page);
    }

    private async Task<CampaignContent> ContentAsync(string campaignId, CancellationToken cancellation) =>
        await CampaignContent.ReadAsync(database, campaignId, cancellation) ?? throw UnknownCampaign();

    public static McpException UnknownCampaign() => new("No campaign has this id. Use list_campaigns.");
}

/// <summary>The journal of a team, line by line. The file comes from a table that may be newer, so nothing is taken for granted.</summary>
public static class JournalText
{
    public static IEnumerable<string> Of(StoredTeam team, string campaignId)
    {
        using JsonDocument file = JsonDocument.Parse(team.File);
        JsonElement root = file.RootElement.GetProperty("team");
        List<string> lines = [$"Team \"{team.Name}\". Characters: {string.Join(", ", team.Characters)}."];
        // A game opens with a line that names its campaign; what follows belongs to it.
        bool here = false;
        foreach (JsonElement line in root.GetProperty("journal").EnumerateArray())
        {
            string kind = Text(line, "kind");
            if (kind == "game")
                here = Text(line, "campaignId") == campaignId;
            if (here)
                lines.Add(Line(line, kind));
        }
        return lines;
    }

    private static string Line(JsonElement line, string kind)
    {
        string detail = kind switch
        {
            "game" => $"== Game, session \"{Text(line, "session")}\"",
            "scene" => $"Scene \"{Text(line, "text")}\"",
            "roll" when line.TryGetProperty("reading", out JsonElement reading) && reading.ValueKind == JsonValueKind.Object =>
                $"{Text(line, "who")} rolled {Text(line, "text")}: {Text(reading, "total")} {Text(reading, "verdict")}",
            "gauge" => $"{Text(line, "who")}, {Text(line, "text")}: {Text(line, "before")} -> {Text(line, "after")}",
            _ => $"{Text(line, "who")}: {Text(line, "text")}",
        };
        bool secret = line.TryGetProperty("secret", out JsonElement mark) && mark.ValueKind == JsonValueKind.True;
        return $"{line.GetProperty("at").GetDateTimeOffset():yyyy-MM-dd HH:mm} {(secret ? "[secret] " : "")}{detail}";
    }

    private static string Text(JsonElement line, string name) =>
        line.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";
}
