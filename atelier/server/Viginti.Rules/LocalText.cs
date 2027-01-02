using System.Text.Json;
using System.Text.Json.Serialization;

namespace Viginti.Rules;

/// <summary>Written as a text, or as one text by language: <c>{ "fr": "Force", "en": "Strength" }</c>.</summary>
[JsonConverter(typeof(LocalTextConverter))]
public sealed record LocalText(string Fr, string En)
{
    /// <summary>In the language of whoever reads it.</summary>
    public override string ToString() => Texts.IsEnglish() ? En : Fr;

    /// <summary>The same, with the value of each formula written between braces.</summary>
    public string Fill(Func<Formula, int> read) => Cut(ToString()).Aggregate("", (told, part) =>
        told + (part.IsFormula ? $"{read(new Formula(part.Text))}" : part.Text));

    /// <summary>Those of every language.</summary>
    [JsonIgnore]
    public IEnumerable<Formula> Formulas => new[] { Fr, En }.Distinct().SelectMany(Cut).Where(part => part.IsFormula).Select(part => new Formula(part.Text));

    private static IEnumerable<(string Text, bool IsFormula)> Cut(string text)
    {
        for (int start = 0; start < text.Length;)
        {
            int open = text.IndexOf('{', start);
            int close = open < 0 ? -1 : text.IndexOf('}', open);
            if (close < 0)
            {
                yield return (text[start..], false);
                yield break;
            }
            yield return (text[start..open], false);
            yield return (text[(open + 1)..close], true);
            start = close + 1;
        }
    }
}

public sealed class LocalTextConverter : JsonConverter<LocalText>
{
    public override LocalText Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
            return new LocalText(reader.GetString()!, reader.GetString()!);
        Dictionary<string, string>? texts = JsonSerializer.Deserialize<Dictionary<string, string>>(ref reader, options);
        string? french = texts?.GetValueOrDefault("fr");
        string? english = texts?.GetValueOrDefault("en");
        return new LocalText(french ?? english ?? throw new JsonException(), english ?? french!);
    }

    public override void Write(Utf8JsonWriter writer, LocalText value, JsonSerializerOptions options)
    {
        if (value.Fr == value.En)
        {
            writer.WriteStringValue(value.Fr);
            return;
        }
        writer.WriteStartObject();
        writer.WriteString("fr", value.Fr);
        writer.WriteString("en", value.En);
        writer.WriteEndObject();
    }
}
