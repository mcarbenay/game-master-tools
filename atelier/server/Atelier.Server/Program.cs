using Atelier.Server.Campaigns;
using Atelier.Server.Data;
using Atelier.Server.Lore;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<AtelierDatabase>();
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.RespectNullableAnnotations = true;
    options.SerializerOptions.RespectRequiredConstructorParameters = true;
});

WebApplication app = builder.Build();
await app.Services.GetRequiredService<AtelierDatabase>().CreateIndexesAsync();

app.UseDefaultFiles();
app.UseStaticFiles();
app.MapCampaigns();
app.MapLore();
app.MapGet("/sante", async (AtelierDatabase database, CancellationToken cancellation) =>
{
    await database.PingAsync(cancellation);
    return Results.Text("ok");
});
app.MapFallback("/api/{**path}", () => Results.NotFound());
app.MapFallbackToFile("index.html");
app.Run();

public partial class Program;
