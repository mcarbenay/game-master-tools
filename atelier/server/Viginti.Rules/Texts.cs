using System.Globalization;

namespace Viginti.Rules;

/// <summary>What the rules say to people. It is written in French in the code, and translated here.</summary>
public static class Texts
{
    /// <summary>Told by the application: the language of the table, or of whoever asks.</summary>
    public static Func<bool> IsEnglish { get; set; } = () => false;

    public static string Say(FormattableString text) => string.Format(
        CultureInfo.InvariantCulture, IsEnglish() ? InEnglish.GetValueOrDefault(text.Format, text.Format) : text.Format, text.GetArguments());

    private static readonly Dictionary<string, string> InEnglish = new()
    {
        ["Jet demandé par le MJ."] = "Roll asked for by the GM.",
        ["Lance le dé."] = "Throw the die.",
        ["Lance le dé {0} sur {1}."] = "Throw die {0} of {1}.",
        ["{0} : lance le dé."] = "{0}: throw the die.",
        ["{0} : lance le dé {1} sur {2}."] = "{0}: throw die {1} of {2}.",
        ["Relance ce dé."] = "Throw this die again.",
        ["Relance : le résultat comptera {0} fois."] = "Throw again: the result will count {0} times.",
        ["{0} compte {1} fois."] = "{0} counts {1} times.",
        ["Quel est le résultat des dés ?"] = "What do the dice show?",
        ["Dés"] = "Dice",
        ["{0} à lancer : {1}. {2}"] = "{0} to throw: {1}. {2}",
        ["{0} : {1}"] = "{0}: {1}",
        ["Combien de {0} ?"] = "How many dice show {0}?",
        ["Combien de {0} ou plus ?"] = "How many dice show {0} or more?",
        ["Combien de {0} ou moins ?"] = "How many dice show {0} or less?",
        ["Ce dé ne peut pas faire {0}."] = "This die cannot show {0}.",
        ["la formule est trop longue"] = "the formula is too long",
        ["« {0} » n’a pas de sens dans une formule"] = "“{0}” means nothing in a formula",
        ["« {0} » n’a pas le bon nombre de valeurs"] = "“{0}” does not have the right number of values",
        ["« {0} » n’est pas une fonction"] = "“{0}” is not a function",
        ["la formule n’est pas finie"] = "the formula is not finished",
        ["« {0} » n’est pas à sa place dans la formule"] = "“{0}” is out of place in the formula",
        ["Ce fichier est vide."] = "This file is empty.",
        ["Ligne {0} : le fichier est mal écrit, ou il manque quelque chose. {1}"] = "Line {0}: the file is badly written, or something is missing. {1}",
        ["Ligne {0}, « {1} » : cette valeur est inconnue ou mal écrite."] = "Line {0}, “{1}”: this value is unknown or badly written.",
        ["Ce pack vient d’une version plus récente de Viginti. Fais la mise à jour, puis réessaie."] = "This pack comes from a newer version of Viginti. Update, then try again.",
        ["Ce pack est écrit dans un ancien format. Le guide des packs explique le nouveau."] = "This pack is written in an old format. The guide to the packs explains the new one.",
        ["une liste contient un élément vide"] = "a list contains an empty item",
        ["la liste est trop longue"] = "the list is too long",
        ["« {0} » n’est pas un groupe"] = "“{0}” is not a group",
        ["demande « wounds » ou « gives », et pas les deux"] = "needs “wounds” or “gives”, and not both",
        ["ne va qu’avec des cases"] = "only goes with boxes",
        ["ne va qu’avec un seul dé à cent faces"] = "only goes with a single hundred-sided die",
        ["ne va qu’avec « again »"] = "only goes with “again”",
        ["« {0} » a déjà un sens dans les formules"] = "“{0}” already means something in the formulas",
        ["« {0} » sert déjà ailleurs"] = "“{0}” is already used elsewhere",
        ["n’accepte que des lettres minuscules sans accent, des chiffres et des tirets"] = "only takes lower case letters without accents, digits and hyphens",
        ["est vide ou trop long"] = "is empty or too long",
        ["« {0} » n’existe pas dans ce pack"] = "“{0}” does not exist in this pack",
        ["est absent ou hors limites"] = "is missing or out of range",
        ["« {0} » : {1}."] = "“{0}”: {1}.",
        ["trop de calculs se suivent"] = "too many calculations follow each other",
        ["« {0} » n’est pas encore lancé"] = "“{0}” is not thrown yet",
        ["« {0} » dépend de lui-même"] = "“{0}” depends on itself",
    };
}
