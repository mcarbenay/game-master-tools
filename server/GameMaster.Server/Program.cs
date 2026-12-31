using GameMaster.Server.Ambiance.Audio;
using GameMaster.Server.Ambiance.Library;
using GameMaster.Server.Ambiance.Remote;
using GameMaster.Server.Ambiance.Scenes;
using GameMaster.Server.Ambiance.Settings;
using GameMaster.Server.Table;
using GameMaster.Server.Updates;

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
builder.Services.AddSingleton<CampaignFolder>();
builder.Services.AddSingleton<TableService>();
builder.Services.AddSingleton<StateBroadcaster>();
builder.Services.AddHostedService(services => services.GetRequiredService<StateBroadcaster>());
builder.Services.AddSingleton<UpdateService>();
builder.Services.AddHostedService(services => services.GetRequiredService<UpdateService>());
builder.Services.ConfigureHttpJsonOptions(options => AppJson.Configure(options.SerializerOptions));
builder.Services.AddSignalR().AddJsonProtocol(options => AppJson.Configure(options.PayloadSerializerOptions));

WebApplication app = builder.Build();
app.Logger.LogInformation("Données : {Directory}", app.Services.GetRequiredService<SettingsStore>().DataDirectory);
app.Services.GetRequiredService<SoundLibrary>().Start();
await app.Services.GetRequiredService<TableService>().StartAsync();

app.UseWhen(context => context.Request.Path.StartsWithSegments("/ambiance/direct")
    || context.Request.Path.StartsWithSegments(UpdateEndpoints.Path)
    || context.Request.Path.StartsWithSegments(TableEndpoints.Path), branch => branch.Use(async (context, next) =>
{
    if (SameOrigin.IsAllowed(context.Request))
        await next(context);
    else
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
}));
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapHub<RemoteHub>("/ambiance/direct");
app.MapUpdates();
app.MapTable();
app.MapGet("/sante", () => Results.Text("ok"));
app.Run();

public partial class Program;
