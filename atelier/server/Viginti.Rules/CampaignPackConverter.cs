using System.Text.Json;
using System.Text.Json.Serialization;

namespace Viginti.Rules;

/// <summary>The pack inside a campaign. One written before the rules were formulas is left out, and the rest can still be read.</summary>
public sealed class CampaignPackConverter : JsonConverter<SystemPack>
{
    public override SystemPack? Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        using JsonDocument pack = JsonDocument.ParseValue(ref reader);
        return PackFile.ReadFrom(pack.RootElement);
    }

    public override void Write(Utf8JsonWriter writer, SystemPack value, JsonSerializerOptions options) => writer.WriteRawValue(PackFile.Write(value));
}
