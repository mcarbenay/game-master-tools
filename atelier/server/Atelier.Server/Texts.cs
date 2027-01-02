using System.Globalization;
using Microsoft.AspNetCore.Localization;

namespace Atelier.Server;

/// <summary>What the server says to people. It is written in French in the code, and translated here.</summary>
public static class Texts
{
    public static RequestLocalizationOptions Languages => new()
    {
        DefaultRequestCulture = new RequestCulture("", "fr"),
        SupportedCultures = [CultureInfo.InvariantCulture],
        SupportedUICultures = [new CultureInfo("fr"), new CultureInfo("en")],
    };

    /// <summary>In the language of the request being answered.</summary>
    public static string Say(FormattableString text) => string.Format(
        CultureInfo.InvariantCulture,
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "en"
            ? InEnglish.GetValueOrDefault(text.Format, text.Format)
            : text.Format,
        text.GetArguments());

    private static readonly Dictionary<string, string> InEnglish = new()
    {
        ["Un volume ou une puissance est hors limites."] = "A volume or a power is out of range.",
        ["La couleur n’est pas valide."] = "The colour is not valid.",
        ["Trop de sons."] = "Too many sounds.",
        ["Ce pack vient d’une version plus récente de Viginti. Mets cet atelier à jour, puis réessaie."] = "This pack comes from a newer version of Viginti. Update this workshop, then try again.",
        ["Ligne {0} : le fichier est mal écrit, ou il manque quelque chose. {1}"] = "Line {0}: the file is badly written, or something is missing. {1}",
        ["Ligne {0}, « {1} » : cette valeur est inconnue ou mal écrite."] = "Line {0}, “{1}”: this value is unknown or badly written.",
        ["ne va qu’avec des cases"] = "only goes with boxes",
        ["« advantage » et « risk » ne vont qu’avec « pool »"] = "“advantage” and “risk” only go with “pool”",
        ["une liste contient un élément vide"] = "a list contains an empty item",
        ["la liste est trop longue"] = "the list is too long",
        ["« {0} » n’est pas un groupe"] = "“{0}” is not a group",
        ["doit valoir {0} avec « doubleOn » ou « botchOn »"] = "must be {0} with “doubleOn” or “botchOn”",
        ["« {0} » sert déjà ailleurs"] = "“{0}” is already used elsewhere",
        ["n’accepte que des lettres minuscules sans accent, des chiffres et des tirets"] = "only takes lower case letters without accents, digits and hyphens",
        ["est vide ou trop long"] = "is empty or too long",
        ["« {0} » n’existe pas dans ce pack"] = "“{0}” does not exist in this pack",
        ["est absent ou hors limites"] = "is missing or out of range",
        ["« {0} » : {1}."] = "“{0}”: {1}.",
        ["L’identifiant « {0} » est réservé."] = "The id “{0}” is reserved.",
        ["Cet atelier a déjà la version {0} de ce pack, plus récente que la version {1}."] = "This workshop already has version {0} of this pack, newer than version {1}.",
        ["La campagne « {0} » utilise ce pack."] = "The campaign “{0}” uses this pack.",
        ["Ce fichier n’est pas un pack."] = "This file is not a pack.",
        ["Ce jeu n’existe pas."] = "This game does not exist.",
        ["Le système de jeu de cette campagne est abîmé. {0}"] = "The game system of this campaign is damaged. {0}",
        ["Le nom est vide."] = "The name is empty.",
        ["Le nom dépasse {0} caractères."] = "The name is longer than {0} characters.",
        ["Un texte dépasse {0} caractères."] = "A text is longer than {0} characters.",
        ["Ce fichier n’est pas une campagne."] = "This file is not a campaign.",
        ["Ce fichier vient d’une version plus récente de Viginti. Mets cet atelier à jour, puis réessaie."] = "This file comes from a newer version of Viginti. Update this workshop, then try again.",
        ["Ce fichier de campagne est abîmé."] = "This campaign file is damaged.",
        ["{0} (copie)"] = "{0} (copy)",
        ["{0} (avant l’import du {1})"] = "{0} (before the import of {1})",
        ["Impossible d’écrire les fichiers. Vérifie que la bibliothèque est accessible et qu’il reste de la place."] = "Cannot write the files. Check that the library is within reach and that there is room left.",
        ["Trop de mots-clés."] = "Too many keywords.",
        ["Une image ne peut pas devenir un son, ni l’inverse."] = "A picture cannot become a sound, nor the other way round.",
        ["Ce format n’est pas pris en charge."] = "This format is not supported.",
        ["Le dossier de la bibliothèque est introuvable."] = "The library folder cannot be found.",
        ["Ce fichier est vide."] = "This file is empty.",
        ["Impossible d’écrire dans le dossier de la bibliothèque."] = "Cannot write to the library folder.",
        ["Le nombre de cases est hors limites."] = "The number of squares is out of range.",
        ["La forme de l’objet n’est pas valable."] = "The shape of the item is not valid.",
        ["Trop de pièces, de pions ou d’objets."] = "Too many rooms, tokens or items.",
        ["Un nom dépasse {0} caractères."] = "A name is longer than {0} characters.",
        ["Une position est hors de la carte."] = "A position is outside the map.",
        ["La taille d’une case n’est pas valable."] = "The size of a square is not valid.",
        ["Ce fichier n’est pas une carte Universal VTT, ou il n’a pas d’image."] = "This file is not a Universal VTT map, or it has no picture.",
        ["Trop de liens."] = "Too many links.",
        ["Cette équipe est trop grosse."] = "This team is too big.",
        ["Ce fichier n’est pas une équipe, ou il vient d’une version plus récente de Viginti."] = "This file is not a team, or it comes from a newer version of Viginti.",
        ["Ce code n’est pas le bon, ou il ne sert plus. Demandes-en un nouveau dans l’atelier."] = "This is not the right code, or it no longer works. Ask the workshop for a new one.",
        ["Laisser « {0} » entrer dans ton atelier ?"] = "Let “{0}” into your workshop?",
        ["Il pourra lire tes campagnes, secrets compris, et les modifier. Chaque changement peut être annulé dans l’atelier."] = "It will be able to read your campaigns, secrets included, and to change them. Each change can be undone in the workshop.",
        ["Tu reviendras ensuite sur {0}. Si tu n’as rien demandé, ferme cette page."] = "You will then go back to {0}. If you did not ask for anything, close this page.",
        ["Code donné par l’atelier, dans « Configuration »"] = "Code given by the workshop, under “Settings”",
        ["Autoriser"] = "Allow",
        ["Refuser"] = "Refuse",
        ["Cette demande n’est pas valable."] = "This request is not valid.",
        ["Retire le connecteur de Claude, puis ajoute-le de nouveau. Rien n’a été autorisé."] = "Remove the connector from Claude, then add it again. Nothing was allowed.",
        ["Il faut une adresse complète en https, comme https://mcp.exemple.fr, sans rien après le nom."] = "It takes a whole https address, such as https://mcp.example.org, with nothing after the name.",
        ["Ce n’est ni une image ni un son que la bibliothèque sait lire."] = "This is neither a picture nor a sound that the library can read.",
        ["L’envoi a été coupé. Réessaie."] = "The transfer was cut off. Try again.",
        ["Ce fichier dépasse {0} Mo."] = "This file is larger than {0} MB.",
        ["Il faut un lien public qui commence par https."] = "It takes a public link that starts with https.",
        ["Le site a répondu {0}."] = "The site answered {0}.",
        ["Impossible de joindre ce site, ou son adresse n’est pas publique."] = "Cannot reach this site, or its address is not public.",
        ["Le site met trop longtemps à répondre."] = "The site takes too long to answer.",
        ["Ce lien ne sert plus."] = "This link no longer works.",
        ["Demandes-en un nouveau à l’IA."] = "Ask the AI for a new one.",
        ["Envoyer des images et des sons"] = "Send pictures and sounds",
        ["Ils iront dans la bibliothèque de ton atelier et dans la campagne. Reviens ensuite le dire à l’IA."] = "They will go to the library of your workshop and to the campaign. Then go back and tell the AI.",
        ["Choisir les fichiers"] = "Choose the files",
        ["envoi…"] = "sending…",
        ["envoyé"] = "sent",
        ["l’envoi a été coupé"] = "the transfer was cut off",
    };
}
