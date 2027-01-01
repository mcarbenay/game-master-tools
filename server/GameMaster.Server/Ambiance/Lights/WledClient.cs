using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace GameMaster.Server.Ambiance.Lights;

/// <param name="State">What it shows, as WLED writes it.</param>
/// <param name="Uptime">Seconds since it was plugged in.</param>
public sealed record WledStatus(string Id, string Name, long Uptime, JsonObject State)
{
    public LampSegment[] Segments =>
        [.. State["seg"]!.AsArray().OfType<JsonObject>().Select(one => new LampSegment(
            (int?)one["id"] ?? 0, ((string?)one["n"])?.Trim() ?? "", (int?)one["start"] ?? 0, (int?)one["stop"] ?? 0))];
}

/// <summary>
/// Talks to one WLED controller: https://kno.wled.ge/interfaces/json-api/. One request at a time, it is a tiny machine.
/// Where segments are given, the others stay as they are. Null is for the whole lamp.
/// </summary>
public sealed class WledClient(string address)
{
    private const string Still = "Solid";
    private const int FadeTenths = 20;
    private const int QuickTenths = 2;

    private static readonly HttpClient Http = new(new SocketsHttpHandler
    {
        ConnectTimeout = TimeSpan.FromSeconds(2),
        AllowAutoRedirect = false,
        UseProxy = false, // Always on the local network.
    })
    {
        Timeout = TimeSpan.FromSeconds(4),
        MaxResponseContentBufferSize = 1_000_000,
    };

    private string[]? _effects;

    /// <exception cref="HttpRequestException">Nothing answers, or it is not a WLED.</exception>
    public async Task<WledStatus> ReadAsync(CancellationToken cancellation)
    {
        JsonNode? answer = await GetAsync("json/si", cancellation);
        try
        {
            if (answer?["info"] is JsonObject info
                && answer["state"] is JsonObject state
                && (string?)info["mac"] is { Length: > 0 } mac
                && state["seg"] is JsonArray)
            {
                string name = ((string?)info["name"])?.Trim() is { Length: > 0 } given ? given : "WLED";
                return new WledStatus(mac, name, (long?)info["uptime"] ?? 0, state);
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or FormatException)
        {
            // Told below.
        }
        throw new HttpRequestException("Not a WLED.");
    }

    public Task ShowAsync(SceneLight light, float brightness, WledStatus status, int[]? segments, CancellationToken cancellation) =>
        ShowAsync(light, brightness, status, segments, FadeTenths, cancellation);

    private async Task ShowAsync(
        SceneLight light, float brightness, WledStatus status, int[]? segments, int tenths, CancellationToken cancellation)
    {
        Look look = LookOf(light);
        int number = look.Effect == Still ? 0 : await NumberOfAsync(look.Effect, cancellation);
        JsonObject body = Level(light, brightness, status, segments);
        body["tt"] = tenths;
        foreach (JsonObject segment in Segments(body).Where(segment => segments is null || segments.Contains(IdOf(segment))))
        {
            segment["frz"] = false;
            segment["fx"] = number;
            segment["sx"] = look.Speed;
            segment["ix"] = look.Intensity;
            segment["pal"] = look.Palette;
            segment["col"] = new JsonArray([.. look.Colors.Select(Color)]);
            // The options of an effect stay when it changes: back to those that ours expect.
            segment["c1"] = 0;
            segment["o1"] = false;
            segment["o2"] = false;
            segment["o3"] = true;
        }
        await SendAsync(body, cancellation);
    }

    public async Task SetBrightnessAsync(SceneLight light, float brightness, int[]? segments, CancellationToken cancellation)
    {
        JsonObject body = Level(light, brightness, await ReadAsync(cancellation), segments);
        body["tt"] = QuickTenths;
        await SendAsync(body, cancellation);
    }

    public Task SwitchOffAsync(WledStatus status, int[]? segments, CancellationToken cancellation) =>
        SwitchOffAsync(status, segments, FadeTenths, cancellation);

    private Task SwitchOffAsync(WledStatus status, int[]? segments, int tenths, CancellationToken cancellation)
    {
        JsonObject body = new() { ["tt"] = tenths };
        if (segments is null)
            body["on"] = false;
        else
            body["seg"] = new JsonArray([.. Known(status.State, segments).Select(id => new JsonObject { ["id"] = id, ["on"] = false })]);
        return SendAsync(body, cancellation);
    }

    /// <summary>Gives back a state read before.</summary>
    public async Task RestoreAsync(JsonObject before, int[]? segments, CancellationToken cancellation)
    {
        JsonObject body = new() { ["tt"] = FadeTenths };
        if (segments is null)
        {
            body["on"] = before["on"]?.DeepClone();
            body["bri"] = before["bri"]?.DeepClone();
            // A playlist or a preset goes on by itself: its number says more than what it showed at that moment.
            if (new[] { "pl", "ps" }.Select(key => (int?)before[key] ?? -1).FirstOrDefault(number => number > 0) is > 0 and int preset)
                body["ps"] = preset;
            else
                body["seg"] = before["seg"]?.DeepClone();
            await SendAsync(body, cancellation);
            return;
        }

        JsonObject now = (await ReadAsync(cancellation)).State;
        HashSet<int> known = [.. Segments(now).Select(IdOf)];
        List<JsonNode> given = [.. Segments(before).Where(one => segments.Contains(IdOf(one)) && known.Contains(IdOf(one))).Select(one => one.DeepClone())];
        // The lamp was off, and lit for our segments alone: unless someone uses the others since then, it goes off again.
        if (!IsOn(before) && !Segments(now).Any(one => !segments.Contains(IdOf(one)) && IsOn(one)))
        {
            body["on"] = false;
            body["bri"] = before["bri"]?.DeepClone();
            given.AddRange(Segments(before)
                .Where(one => !segments.Contains(IdOf(one)) && known.Contains(IdOf(one)))
                .Select(one => new JsonObject { ["id"] = IdOf(one), ["on"] = IsOn(one) }));
        }
        body["seg"] = new JsonArray([.. given]);
        await SendAsync(body, cancellation);
    }

    /// <summary>Blinks, to know which one it is.</summary>
    public async Task BlinkAsync(int[]? segments, CancellationToken cancellation)
    {
        WledStatus before = await ReadAsync(cancellation);
        SceneLight gold = new("#ffb35c", 0.5f, LightMovement.Fixed);
        try
        {
            for (int flash = 0; flash < 3; flash++)
            {
                await ShowAsync(gold, 1f, before, segments, 0, cancellation);
                await Task.Delay(400, cancellation);
                await SwitchOffAsync(before, segments, 0, cancellation);
                await Task.Delay(300, cancellation);
            }
        }
        finally
        {
            await RestoreAsync(before.State, segments, CancellationToken.None);
        }
    }

    private sealed record Look(string Effect, int Speed, int Intensity, int Palette, int[][] Colors);

    /// <summary>
    /// With one colour, the effect makes it lighter and darker. With more, WLED blends them in a palette,
    /// and most effects also take the second one as their background.
    /// </summary>
    private static Look LookOf(SceneLight light)
    {
        const int none = 0, two = 3, three = 4; // "Default", "* Colors 1&2" and "* Color Gradient".
        int blend = light.Color3 is not null ? three : light.Color2 is not null ? two : none;
        int[] black = [0, 0, 0];
        int[] first = SceneLight.Rgb(light.Color);
        int[] second = light.Color2 is { } color2 ? SceneLight.Rgb(color2) : black;
        int[] third = light.Color3 is { } color3 ? SceneLight.Rgb(color3) : black;
        int[] shade = SceneLight.Rgb(light.Color2 ?? light.Color, light.Color2 is null ? 0.25f : 0.4f);
        return light.Movement switch
        {
            LightMovement.Candle => new("Candle Multi", 96, 224, blend, [first, shade, third]),
            LightMovement.Flames when blend == none => new("Fire Flicker", 120, 180, none, [first, black, black]),
            // The former one would leave each colour at its place along the strip.
            LightMovement.Flames => new("Fill Noise", 128, 128, blend, [first, second, third]),
            // The first colour is the one of the sky, the second the one of the lightning.
            LightMovement.Storm => new("Lightning", 128, 128, none, [light.Color2 is null ? [255, 255, 255] : second, SceneLight.Rgb(light.Color, 0.4f), black]),
            // From the first to the second. A third one joins the first.
            LightMovement.Breathing => new("Breathe", 60, 128, blend == three ? three : none, [first, light.Color2 is null ? shade : second, third]),
            LightMovement.Water => new("Lake", 60, 128, blend, [first, second, third]),
            _ when blend == none => new(Still, 128, 128, none, [first, black, black]),
            _ => new("Palette", 0, 128, blend, [first, second, third]),
        };
    }

    private static JsonObject Level(SceneLight light, float brightness, WledStatus status, int[]? segments)
    {
        float level = 255 * light.Power * brightness;
        bool lit = level > 0;
        if (segments is null)
        {
            return new JsonObject
            {
                ["on"] = lit,
                ["bri"] = Round(level),
                ["seg"] = new JsonArray([.. Segments(status.State).Select(one => new JsonObject { ["id"] = IdOf(one), ["on"] = true, ["bri"] = 255 })]),
            };
        }

        // The brightness of the lamp belongs to the other segments too: ours make up for it, as far as they can.
        bool wasOn = IsOn(status.State);
        int lamp = wasOn && (int?)status.State["bri"] is > 0 and int current ? current : 255;
        JsonArray given = [.. Known(status.State, segments).Select(id => new JsonObject { ["id"] = id, ["on"] = lit, ["bri"] = Round(level * 255 / lamp) })];
        JsonObject body = new() { ["seg"] = given };
        if (!wasOn)
        {
            body["on"] = true;
            body["bri"] = lamp;
            foreach (int other in Segments(status.State).Select(IdOf).Except(segments))
                given.Add(new JsonObject { ["id"] = other, ["on"] = false });
        }
        return body;
    }

    private static int Round(float level) => Math.Clamp((int)MathF.Round(level), 1, 255);

    private static IEnumerable<JsonObject> Segments(JsonObject state) => state["seg"]?.AsArray().OfType<JsonObject>() ?? [];

    private static int IdOf(JsonObject segment) => (int?)segment["id"] ?? 0;

    private static bool IsOn(JsonObject part) => (bool?)part["on"] ?? false;

    /// <summary>Without those that were removed in WLED: naming them would create them again.</summary>
    private static IEnumerable<int> Known(JsonObject state, int[] segments) => Segments(state).Select(IdOf).Intersect(segments);

    private static JsonNode Color(int[] rgb) => new JsonArray([.. rgb.Select(part => (JsonNode)part)]);

    /// <summary>The effects keep their names from one version to the next, rather than their numbers. Without this one, the colour stays still.</summary>
    private async Task<int> NumberOfAsync(string effect, CancellationToken cancellation)
    {
        _effects ??= await GetAsync("json/eff", cancellation) is JsonArray names
            ? [.. names.Select(name => name?.GetValueKind() == JsonValueKind.String ? ((string)name!).Split('@')[0] : "")]
            : [];
        return Math.Max(0, Array.IndexOf(_effects, effect));
    }

    private async Task<JsonNode?> GetAsync(string path, CancellationToken cancellation)
    {
        try
        {
            return JsonNode.Parse(await Http.GetStringAsync($"http://{address}/{path}", cancellation));
        }
        catch (JsonException exception)
        {
            throw new HttpRequestException("Not a WLED.", exception);
        }
    }

    private async Task SendAsync(JsonObject body, CancellationToken cancellation)
    {
        // With its length announced: the small server of WLED does not read a body sent in chunks.
        using StringContent content = new(body.ToJsonString(), Encoding.UTF8, new MediaTypeHeaderValue("application/json"));
        using HttpResponseMessage answer = await Http.PostAsync($"http://{address}/json/state", content, cancellation);
        answer.EnsureSuccessStatusCode();
    }
}
