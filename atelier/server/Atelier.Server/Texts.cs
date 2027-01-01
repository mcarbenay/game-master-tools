using System.Globalization;

namespace Atelier.Server;

/// <summary>What the server says to people. It is written in French in the code, and translated here.</summary>
public static class Texts
{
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
        ["Trop de pièces ou de pions."] = "Too many rooms or tokens.",
        ["Un nom dépasse {0} caractères."] = "A name is longer than {0} characters.",
        ["Une position est hors de la carte."] = "A position is outside the map.",
        ["Trop de liens."] = "Too many links.",
    };
}
