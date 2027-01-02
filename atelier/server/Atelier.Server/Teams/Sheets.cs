using System.Text.Json;
using System.Text.Json.Nodes;
using Viginti.Rules;

namespace Atelier.Server.Teams;

/// <summary>The sheets of a team, with what the table does not write because the rules of the game tell it.</summary>
public static class Sheets
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>Adds the calculated traits and every gauge. The file stays as it came when it cannot be read.</summary>
    public static string Complete(string file, SystemPack pack)
    {
        try
        {
            JsonNode whole = JsonNode.Parse(file)!;
            foreach (JsonNode? character in whole["team"]!["characters"]!.AsArray())
            {
                SheetValues values = new(pack, new Written(
                    (string?)character!["kind"], Numbers(character, "traits"), Read<GaugeState>(character, "gauges"), Numbers(character, "adjustments"),
                    Numbers(whole["team"]!, "gauges")));
                if (character["traits"] is not JsonObject traits)
                    character["traits"] = traits = [];
                foreach (Trait trait in pack.AllTraits.Where(trait => trait.IsComputed))
                    traits[trait.Id] = values.TraitOf(trait.Id);
                character["gauges"] = JsonSerializer.SerializeToNode(values.Gauges, Options);
            }
            return whole.ToJsonString();
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or NullReferenceException or FormatException)
        {
            return file;
        }
    }

    private static Dictionary<string, int> Numbers(JsonNode owner, string name) => Read<int>(owner, name);

    private static Dictionary<string, T> Read<T>(JsonNode owner, string name) => owner[name].Deserialize<Dictionary<string, T>>(Options) ?? [];
}
