using System.Text.Json.Serialization;
using Microsoft.AspNetCore.WebUtilities;

namespace Atelier.Server.Assistant;

public sealed record Registration(
    [property: JsonPropertyName("client_name")] string? Name,
    [property: JsonPropertyName("redirect_uris")] List<string>? RedirectUris);

/// <summary>What an application asks for, on the page where a person answers.</summary>
public sealed record Request(string ClientId, ClientIdentity Client, string RedirectUri, string Challenge, string? State)
{
    public string RedirectOrigin => new Uri(RedirectUri).GetLeftPart(UriPartial.Authority);

    public string Back(string name, string value)
    {
        Dictionary<string, string?> answer = new() { [name] = value };
        if (State is not null)
            answer["state"] = State;
        return QueryHelpers.AddQueryString(RedirectUri, answer);
    }
}

/// <summary>
/// The part of OAuth 2.1 that the assistants need to come in: metadata, registration (RFC 7591),
/// an authorization page and tokens, always with PKCE.
/// </summary>
public static class OAuthEndpoints
{
    public const string McpPath = "/mcp";
    private const string Scope = "atelier";
    private const string OfflineScope = "offline_access";
    private const int MaxName = 60;
    private const int MaxRedirects = 10;

    public static string MetadataAddress(string address) => $"{address}/.well-known/oauth-protected-resource{McpPath}";

    public static void MapOAuth(this IEndpointRouteBuilder routes)
    {
        foreach (string path in new[] { "", McpPath })
        {
            routes.MapGet($"/.well-known/oauth-protected-resource{path}", (HttpContext http) =>
            {
                string address = http.Address();
                return Results.Json(new Dictionary<string, object>
                {
                    ["resource"] = address + McpPath,
                    ["authorization_servers"] = new[] { address },
                    ["scopes_supported"] = new[] { Scope, OfflineScope },
                    ["bearer_methods_supported"] = new[] { "header" },
                    ["resource_name"] = "Viginti",
                });
            }).AllowAnonymous();
        }

        routes.MapGet("/.well-known/oauth-authorization-server", (HttpContext http) =>
        {
            string address = http.Address();
            return Results.Json(new Dictionary<string, object>
            {
                ["issuer"] = address,
                ["authorization_endpoint"] = $"{address}/authorize",
                ["token_endpoint"] = $"{address}/token",
                ["registration_endpoint"] = $"{address}/register",
                ["scopes_supported"] = new[] { Scope, OfflineScope },
                ["response_types_supported"] = new[] { "code" },
                ["grant_types_supported"] = new[] { "authorization_code", "refresh_token" },
                ["token_endpoint_auth_methods_supported"] = new[] { "none" },
                ["code_challenge_methods_supported"] = new[] { "S256" },
            });
        }).AllowAnonymous();

        routes.MapPost("/register", (Registration input, HttpContext http) =>
        {
            if (input.RedirectUris is not { Count: > 0 and <= MaxRedirects } uris || !uris.All(ClientIdentity.IsTrusted))
                return Results.Json(new { error = "invalid_redirect_uri" }, statusCode: StatusCodes.Status400BadRequest);
            string name = string.Concat((input.Name ?? "").Where(letter => !char.IsControl(letter))).Trim();
            ClientIdentity client = new(name is "" ? "MCP" : name.Length > MaxName ? name[..MaxName] : name, uris);
            return Results.Json(
                new Dictionary<string, object>
                {
                    ["client_id"] = client.Sign(http.Settings().Key),
                    ["client_name"] = client.Name,
                    ["redirect_uris"] = client.RedirectUris,
                    ["grant_types"] = new[] { "authorization_code", "refresh_token" },
                    ["response_types"] = new[] { "code" },
                    ["token_endpoint_auth_method"] = "none",
                    ["scope"] = $"{Scope} {OfflineScope}",
                },
                statusCode: StatusCodes.Status201Created);
        }).AllowAnonymous();

        routes.MapGet("/authorize", (HttpContext http) =>
        {
            IQueryCollection query = http.Request.Query;
            (Request? request, IResult? refusal) = Read(http, name => query[name]);
            return refusal ?? ConsentPage.Ask(http, request!, wrongCode: false);
        }).AllowAnonymous();

        routes.MapPost("/authorize", async (HttpContext http, AssistantDoor door, CancellationToken cancellation) =>
        {
            if (!http.Request.HasFormContentType)
                return Results.BadRequest();
            IFormCollection form = await http.Request.ReadFormAsync(cancellation);
            (Request? request, IResult? refusal) = Read(http, name => form[name]);
            if (refusal is not null)
                return refusal;
            if (form["answer"] == "no")
                return Results.Redirect(request!.Back("error", "access_denied"));
            if (!await door.UseCodeAsync(form["code"].ToString(), cancellation))
                return ConsentPage.Ask(http, request!, wrongCode: true);
            string code = door.Agree(request!.ClientId, request.Client.Name, request.RedirectUri, request.Challenge);
            return Results.Redirect(request.Back("code", code));
        }).AllowAnonymous().DisableAntiforgery();

        routes.MapPost("/token", async (HttpContext http, AssistantDoor door, CancellationToken cancellation) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            if (!http.Request.HasFormContentType)
                return Refuse("invalid_request");
            IFormCollection form = await http.Request.ReadFormAsync(cancellation);
            string client = form["client_id"].ToString();
            if (form["resource"].ToString() is { Length: > 0 } resource && !IsHere(http, resource))
                return Refuse("invalid_target");
            IssuedTokens? tokens;
            switch (form["grant_type"].ToString())
            {
                case "authorization_code":
                    tokens = await door.OpenAsync(
                        form["code"].ToString(), client, form["redirect_uri"].ToString(), form["code_verifier"].ToString(), cancellation);
                    break;
                case "refresh_token":
                    tokens = await door.RenewAsync(form["refresh_token"].ToString(), client, cancellation);
                    break;
                default:
                    return Refuse("unsupported_grant_type");
            }
            return tokens is null
                ? Refuse("invalid_grant")
                : Results.Json(new Dictionary<string, object>
                {
                    ["access_token"] = tokens.Access,
                    ["token_type"] = "Bearer",
                    ["expires_in"] = (int)tokens.Lifetime.TotalSeconds,
                    ["refresh_token"] = tokens.Refresh,
                    ["scope"] = $"{Scope} {OfflineScope}",
                });
        }).AllowAnonymous().DisableAntiforgery();
    }

    /// <summary>A wrong application or a wrong way back is told to the person, and never followed.</summary>
    private static (Request? Request, IResult? Refusal) Read(HttpContext http, Func<string, string?> field)
    {
        string? id = field("client_id");
        string? redirectUri = field("redirect_uri");
        if (ClientIdentity.Read(id, http.Settings().Key) is not { } client || redirectUri is null || !client.Accepts(redirectUri))
            return (null, ConsentPage.Refuse(http));

        Request request = new(id!, client, redirectUri, field("code_challenge") ?? "", field("state"));
        if (field("response_type") != "code")
            return (null, Results.Redirect(request.Back("error", "unsupported_response_type")));
        if (request.Challenge.Length == 0 || field("code_challenge_method") != "S256")
            return (null, Results.Redirect(request.Back("error", "invalid_request")));
        if (field("resource") is { Length: > 0 } resource && !IsHere(http, resource))
            return (null, Results.Redirect(request.Back("error", "invalid_target")));
        return (request, null);
    }

    private static bool IsHere(HttpContext http, string resource) => resource.TrimEnd('/') is { } wanted
        && (wanted == http.Address() + McpPath || wanted == http.Address());

    private static IResult Refuse(string error) => Results.Json(new { error }, statusCode: StatusCodes.Status400BadRequest);
}
