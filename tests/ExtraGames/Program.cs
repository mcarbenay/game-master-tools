using System.Text.Json;
using ExtraGames;
using Microsoft.Extensions.FileProviders;

WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
});
WebApplication app = builder.Build();
string root = AppContext.BaseDirectory;

app.MapGet("/games.json", () => Results.File(Path.Combine(root, "games.json"), "application/json"));
app.UseStaticFiles(new StaticFileOptions
{
    RequestPath = "/pages",
    FileProvider = new PhysicalFileProvider(Directory.CreateDirectory(Path.Combine(root, "pages")).FullName),
});

// Another game: two more routes like these, and an entry in games.json.
app.MapPost("/games/highest-alone/start", (StartRequest request) =>
    HighestAlone.Start(request.Players, int.Parse(request.Options["cards"])).ToTurn());
app.MapPost("/games/highest-alone/play", (PlayRequest request) => Explain(request.Language, () =>
    Read<HighestAlone>(request.State).Play(request.PlayerId, Read<Move>(request.Move), request.Players).ToTurn()));

app.Run();

static T Read<T>(JsonElement json) => json.Deserialize<T>(JsonSerializerOptions.Web)!;

static IResult Explain(string language, Func<Turn> play)
{
    try
    {
        return Results.Ok(play());
    }
    catch (Refusal refusal)
    {
        return Results.Text(refusal.In(language), statusCode: StatusCodes.Status400BadRequest);
    }
}
