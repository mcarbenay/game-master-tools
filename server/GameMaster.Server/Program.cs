using GameMaster.Server;
using GameMaster.Server.Ambiance.Audio;
using GameMaster.Server.Ambiance.Library;
using GameMaster.Server.Ambiance.Lights;
using GameMaster.Server.Ambiance.Remote;
using GameMaster.Server.Ambiance.Scenes;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Belote;
using GameMaster.Server.Characters;
using GameMaster.Server.Discovery;
using GameMaster.Server.Extras;
using GameMaster.Server.Horses;
using GameMaster.Server.Locks;
using GameMaster.Server.Maps;
using GameMaster.Server.People;
using GameMaster.Server.Poker;
using GameMaster.Server.Table;
using GameMaster.Server.Tarot;
using GameMaster.Server.Teams;
using GameMaster.Server.Updates;
using GameMaster.Server.Yams;
using Microsoft.AspNetCore.SignalR;

// The static files sit next to the program, wherever it is launched from.
WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
});

string dataDirectory = builder.Configuration["donnees"]
    ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "game-master-tools");
if (string.IsNullOrEmpty(builder.Configuration["urls"]))
    builder.WebHost.UseUrls("http://0.0.0.0:5080");

builder.Services.AddSingleton(services =>
    new SettingsStore(dataDirectory, services.GetRequiredService<ILogger<SettingsStore>>()));
builder.Services.AddSingleton<SoundLibrary>();
builder.Services.AddSingleton<LocalCopies>();
builder.Services.AddSingleton<SceneStore>();
builder.Services.AddSingleton<AudioService>();
builder.Services.AddHostedService(services => services.GetRequiredService<AudioService>());
builder.Services.AddSingleton<ILampFinder, LampFinder>();
builder.Services.AddSingleton<LightService>();
builder.Services.AddHostedService(services => services.GetRequiredService<LightService>());
builder.Services.AddSingleton<CampaignFolder>();
builder.Services.AddSingleton<TableService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<PeopleStore>();
builder.Services.AddSingleton<TableLocks>();
builder.Services.AddSingleton<LockFilter>();
builder.Services.AddSingleton<TeamStore>();
builder.Services.AddSingleton<Journal>();
builder.Services.AddSingleton<TeamSender>();
builder.Services.AddHostedService(services => services.GetRequiredService<TeamSender>());
builder.Services.AddSingleton<TeamMedias>();
builder.Services.AddSingleton<Voices>();
builder.Services.AddSingleton<MapPicture>();
builder.Services.AddSingleton<MapTable>();
builder.Services.AddSingleton<CharacterTable>();
builder.Services.AddSingleton<TableTools>();
builder.Services.AddSingleton<YamsTable>();
builder.Services.AddSingleton<PokerTable>();
builder.Services.AddSingleton<BeloteTable>();
builder.Services.AddSingleton<TarotTable>();
builder.Services.AddSingleton<HorseTable>();
builder.Services.AddSingleton<ExtraLibrary>();
builder.Services.AddSingleton<ExtraTable>();
builder.Services.AddSingleton<Room>();
builder.Services.AddSingleton<GameMasterConnections>();
builder.Services.AddSingleton<StateBroadcaster>();
builder.Services.AddHostedService(services => services.GetRequiredService<StateBroadcaster>());
builder.Services.AddSingleton<UpdateService>();
builder.Services.AddHostedService(services => services.GetRequiredService<UpdateService>());
builder.Services.AddHostedService<TableAnnouncer>();
builder.Services.ConfigureHttpJsonOptions(options => AppJson.Configure(options.SerializerOptions));
builder.Services.AddSignalR(options => options.AddFilter<LockFilter>()).AddJsonProtocol(options => AppJson.Configure(options.PayloadSerializerOptions));

WebApplication app = builder.Build();
app.Logger.LogInformation("Données : {Directory}", app.Services.GetRequiredService<SettingsStore>().DataDirectory);
Viginti.Rules.Texts.IsEnglish = () => Texts.Language == Texts.English;
Texts.Language = app.Services.GetRequiredService<SettingsStore>().Read(s => s.Language);
app.Services.GetRequiredService<SoundLibrary>().Start();
await app.Services.GetRequiredService<TableService>().StartAsync();
app.Services.GetRequiredService<Room>(); // It follows the scenes from the start.

app.UseOldAddresses();

// The commands belong to the game master. The accounts and the common screen are for everyone in the house.
string[] forGameMaster = [RemoteHub.Path, UpdateEndpoints.Path, TableEndpoints.Path];
string[] forEveryone = [PeopleEndpoints.Path, RoomHub.Path, MediaEndpoints.Path, LockEndpoints.Path];
app.UseLocks();
app.Use(async (context, next) =>
{
    bool command = forGameMaster.Any(path => context.Request.Path.StartsWithSegments(path));
    bool guarded = command || forEveryone.Any(path => context.Request.Path.StartsWithSegments(path));
    if (guarded && !SameOrigin.IsAllowed(context.Request))
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
    else if (command && !context.IsGameMaster())
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
    else
        await next(context);
});
// A page names its own scripts: kept by the browser, it would bring back the look of an older version.
StaticFileOptions pages = new()
{
    OnPrepareResponse = file =>
    {
        IHeaderDictionary headers = file.Context.Response.Headers;
        headers.CacheControl = file.Context.Request.Path.StartsWithSegments("/assets") ? "public, max-age=31536000, immutable" : "no-cache";
        if (file.Context.Request.Path.StartsWithSegments(ExtraEndpoints.KitPath))
            headers.AccessControlAllowOrigin = "*"; // The pages of the games are strangers, and a font is refused to them.
    },
};
app.UseDefaultFiles();
app.UseStaticFiles(pages);
app.MapHub<RemoteHub>(RemoteHub.Path);
app.MapHub<RoomHub>(RoomHub.Path);
app.MapPeople();
app.MapLocks();
app.MapTeamMedias();
app.MapUpdates();
app.MapTable();
app.MapExtras();
app.MapFallbackToFile("/screen", "index.html", pages);
app.MapGet("/health", () => Results.Text("ok"));
app.Run();

public partial class Program;
