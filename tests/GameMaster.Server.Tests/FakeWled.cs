using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace GameMaster.Server.Tests;

/// <summary>A lamp that answers like WLED: it keeps the last state it was given.</summary>
public sealed class FakeWled : IAsyncDisposable
{
    private readonly string _mac;
    private readonly int _port;
    private readonly DateTime _started = DateTime.UtcNow.AddHours(-1);
    private WebApplication _site = null!;

    private FakeWled(string mac, int port)
    {
        _mac = mac;
        _port = port;
    }

    public string Address => new Uri(_site.Urls.Single()).Authority;

    /// <summary>Replaced as a whole: a test that waits for a change never sees half of it.</summary>
    public JsonObject State { get; private set; } = JsonNode.Parse("""
        {"on":true,"bri":100,"transition":7,"ps":-1,"pl":-1,
         "seg":[{"id":0,"start":0,"stop":12,"on":true,"bri":255,"fx":0,"col":[[255,160,0],[0,0,0],[0,0,0]]},
                {"id":3,"start":12,"stop":24,"on":true,"bri":255,"fx":9,"col":[[8,8,8],[0,0,0],[0,0,0]]}]}
        """)!.AsObject();

    /// <summary>What it was sent, in order.</summary>
    public List<JsonObject> Received { get; } = [];

    public bool Chunked { get; private set; }

    /// <param name="port">0 for any. The same again for a lamp plugged back in.</param>
    public static async Task<FakeWled> StartAsync(string mac = "aabbccddeeff", int port = 0)
    {
        FakeWled lamp = new(mac, port);
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls($"http://127.0.0.1:{lamp._port}");
        lamp._site = builder.Build();
        lamp._site.MapGet("/json/si", () => Results.Text(lamp.Status()));
        lamp._site.MapGet("/json/eff", () => Results.Text("""["Solid","Blink@!","Breathe@!;!,!;!;01","Candle Multi@!,!;!,!;!;;sx=96","Lightning","Fill Noise@!;!;!","Palette@Shift"]"""));
        lamp._site.MapPost("/json/state", async (HttpRequest request) =>
        {
            JsonObject body = (await JsonNode.ParseAsync(request.Body))!.AsObject();
            lock (lamp.Received)
            {
                lamp.Chunked |= request.ContentLength is null;
                JsonObject next = lamp.State.DeepClone().AsObject();
                foreach ((string key, JsonNode? value) in body.Where(part => part.Key != "seg"))
                    next[key] = value?.DeepClone();
                foreach (JsonObject given in body["seg"]?.AsArray().OfType<JsonObject>() ?? [])
                {
                    JsonNode segment = next["seg"]!.AsArray().Single(one => (int)one!["id"]! == (int)given["id"]!)!;
                    foreach ((string key, JsonNode? value) in given)
                        segment[key] = value?.DeepClone();
                }
                lamp.State = next;
                lamp.Received.Add(body); // Last: the tests also wait for it.
            }
            return Results.Text("""{"success":true}""");
        });
        await lamp._site.StartAsync();
        return lamp;
    }

    public async ValueTask DisposeAsync() => await _site.DisposeAsync();

    private string Status()
    {
        lock (Received)
        {
            return new JsonObject
            {
                ["state"] = State.DeepClone(),
                ["info"] = new JsonObject { ["name"] = "Anneau", ["mac"] = _mac, ["uptime"] = (long)(DateTime.UtcNow - _started).TotalSeconds },
            }.ToJsonString();
        }
    }
}
