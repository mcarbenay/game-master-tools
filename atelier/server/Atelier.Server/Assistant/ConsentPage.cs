using System.Net;

namespace Atelier.Server.Assistant;

/// <summary>What the Internet can see, with <see cref="UploadPage"/>. It gives nothing away about the campaigns.</summary>
public static class ConsentPage
{
    private const string Style = """
        :root { color-scheme: light; font: 16px/1.5 system-ui, sans-serif; color: #25223a; background: #f4f2fa }
        body { max-width: 30rem; margin: 10vh auto; padding: 0 1rem }
        main { background: #fff; border: 1px solid #d9d5e8; border-radius: 12px; padding: 1.5rem }
        h1 { font-size: 1.35rem; margin: 0 0 1rem }
        label { display: block; font-weight: 600 }
        input { display: block; box-sizing: border-box; width: 100%; margin: .4rem 0 1rem; padding: .6rem; font: 1.4rem ui-monospace, monospace; letter-spacing: .15em; text-transform: uppercase; border: 1px solid #8d86ab; border-radius: 8px }
        input[type=file] { font: inherit; letter-spacing: normal; text-transform: none }
        button { font: inherit; padding: .55rem 1.1rem; border-radius: 8px; border: 1px solid #8d86ab; background: #fff; color: inherit; cursor: pointer }
        button.main { background: #4b3f8f; border-color: #4b3f8f; color: #fff }
        .problem { color: #a11d33; font-weight: 600 }
        """;

    public static IResult Ask(HttpContext http, Request request, bool wrongCode)
    {
        string back = new Uri(request.RedirectUri).Host;
        string problem = wrongCode
            ? $"""<p class="problem" role="alert">{Encode(Texts.Say($"Ce code n’est pas le bon, ou il ne sert plus. Demandes-en un nouveau dans l’atelier."))}</p>"""
            : "";
        string hidden = string.Concat(new Dictionary<string, string?>
        {
            ["client_id"] = request.ClientId,
            ["redirect_uri"] = request.RedirectUri,
            ["response_type"] = "code",
            ["code_challenge"] = request.Challenge,
            ["code_challenge_method"] = "S256",
            ["state"] = request.State,
        }.Where(field => field.Value is not null).Select(field => $"""<input type="hidden" name="{field.Key}" value="{Encode(field.Value!)}">"""));
        return Page(http, request.RedirectOrigin, wrongCode ? StatusCodes.Status403Forbidden : StatusCodes.Status200OK, $"""
            <h1>{Encode(Texts.Say($"Laisser « {request.Client.Name} » entrer dans ton atelier ?"))}</h1>
            <p>{Encode(Texts.Say($"Il pourra lire tes campagnes, secrets compris, et les modifier. Chaque changement peut être annulé dans l’atelier."))}</p>
            <p>{Encode(Texts.Say($"Tu reviendras ensuite sur {back}. Si tu n’as rien demandé, ferme cette page."))}</p>
            {problem}
            <form method="post" action="/authorize">
            {hidden}
            <label>{Encode(Texts.Say($"Code donné par l’atelier, dans « Configuration »"))}
            <input name="code" autocomplete="off" autocapitalize="characters" spellcheck="false" maxlength="20" autofocus></label>
            <button class="main" name="answer" value="yes">{Encode(Texts.Say($"Autoriser"))}</button>
            <button name="answer" value="no">{Encode(Texts.Say($"Refuser"))}</button>
            </form>
            """);
    }

    public static IResult Refuse(HttpContext http) => Page(http, null, StatusCodes.Status400BadRequest, $"""
        <h1>{Encode(Texts.Say($"Cette demande n’est pas valable."))}</h1>
        <p>{Encode(Texts.Say($"Retire le connecteur de Claude, puis ajoute-le de nouveau. Rien n’a été autorisé."))}</p>
        """);

    /// <param name="next">Where the form may lead: browsers check it even after a redirect.</param>
    /// <param name="attributes">Of the main element, already encoded.</param>
    /// <param name="nonce">Of the only script that may run, or null for none.</param>
    public static IResult Page(HttpContext http, string? next, int status, string content, string attributes = "", string? nonce = null)
    {
        IHeaderDictionary headers = http.Response.Headers;
        string script = nonce is null ? "" : $"script-src 'nonce-{nonce}'; connect-src 'self'; ";
        headers.ContentSecurityPolicy =
            $"default-src 'none'; {script}style-src 'unsafe-inline'; form-action 'self' {next}; frame-ancestors 'none'; base-uri 'none'";
        headers.CacheControl = "no-store";
        headers["Referrer-Policy"] = "no-referrer";
        headers.XContentTypeOptions = "nosniff";
        string language = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        return Results.Content($"""
            <!doctype html>
            <html lang="{language}">
            <head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><meta name="robots" content="noindex"><title>Viginti</title><style>{Style}</style></head>
            <body><main {attributes}>{content}</main></body>
            </html>
            """, "text/html; charset=utf-8", statusCode: status);
    }

    public static string Encode(string text) => WebUtility.HtmlEncode(text);
}
