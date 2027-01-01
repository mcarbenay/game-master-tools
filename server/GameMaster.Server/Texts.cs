using System.Globalization;

namespace GameMaster.Server;

/// <summary>What the server says to people. It is written in French in the code, and translated here.</summary>
public static class Texts
{
    public const string French = "fr";
    public const string English = "en";

    private static volatile string _language = French;

    /// <summary>The same for the whole table, chosen by the game master. French when it is unknown.</summary>
    public static string Language
    {
        get => _language;
        set => _language = value == English ? English : French;
    }

    public static string Say(FormattableString text) => Say(text, Language);

    public static string Say(FormattableString text, string language) => string.Format(
        CultureInfo.InvariantCulture,
        language == English ? InEnglish.GetValueOrDefault(text.Format, text.Format) : text.Format,
        text.GetArguments());

    private static readonly Dictionary<string, string> InEnglish = new()
    {
        ["Un son de la scène « {0} » n'est plus dans la bibliothèque."] = "A sound of the scene “{0}” is no longer in the library.",
        ["{0} sons de la scène « {1} » ne sont plus dans la bibliothèque."] = "{0} sounds of the scene “{1}” are no longer in the library.",
        ["Ce son n'est plus dans la bibliothèque."] = "This sound is no longer in the library.",
        ["Le fichier réseau est inaccessible."] = "The file on the network is out of reach.",
        ["Ce fichier est illisible ou son format n'est pas reconnu."] = "This file cannot be read, or its format is unknown.",
        ["Cette scène n'existe plus."] = "This scene no longer exists.",
        ["Cette scène se modifie dans l'atelier."] = "This scene is edited in the workshop.",
        ["Donne un nom à la scène."] = "Give the scene a name.",
        ["{0} est le MJ. Pour ajouter un appareil au MJ, affiche le QR code depuis sa tablette."] = "{0} is the GM. To add a device for the GM, show the QR code from their tablet.",
        ["La table a déjà un MJ."] = "The table already has a GM.",
        ["Ce QR code a déjà servi ou n'est plus valable. Affiches-en un nouveau sur la tablette du MJ."] = "This QR code has already been used or has expired. Show a new one on the GM's tablet.",
        ["La table n'a pas de MJ."] = "The table has no GM.",
        ["Passe d'abord la main à quelqu'un d'autre."] = "Hand over to someone else first.",
        ["Il y a trop de monde sur cette table. Le MJ peut retirer d'anciens joueurs."] = "There are too many people at this table. The GM can remove old players.",
        ["Cette personne n'est plus sur la table."] = "This person is no longer at the table.",
        ["Écris ton nom."] = "Write your name.",
        ["Ce nom est trop long ({0} lettres au plus)."] = "This name is too long ({0} letters at most).",
        ["Ce fichier n'est pas une campagne."] = "This file is not a campaign.",
        ["Ce fichier vient d'une version plus récente de Viginti. Mets la table à jour, puis réessaie."] = "This file comes from a newer version of Viginti. Update the table, then try again.",
        ["Ce fichier de campagne est abîmé."] = "This campaign file is damaged.",
        ["Ce fichier de campagne est abîmé ou incomplet."] = "This campaign file is damaged or incomplete.",
        ["Ce fichier n'est pas une campagne, ou il est incomplet."] = "This file is not a campaign, or it is incomplete.",
        ["Cette session n'existe plus."] = "This session no longer exists.",
        ["Lance le dé."] = "Throw the die.",
        ["Désastre ? Lance le dé {0} sur {1}."] = "Botch? Throw die {0} of {1}.",
        ["Désastre"] = "Botch",
        ["Désastre, {0} fois"] = "Botch, {0} times",
        ["Échec catastrophique"] = "Catastrophic failure",
        ["Le dé compte pour zéro. Pas de désastre."] = "The die counts as zero. No botch.",
        ["Relance : le résultat comptera {0} fois."] = "Throw again: the result will count {0} times.",
        ["{0} compte {1} fois."] = "{0} counts {1} times.",
        ["Réussi"] = "Success",
        ["Raté"] = "Failure",
        ["Quel est le résultat des dés ?"] = "What do the dice show?",
        ["Il fallait {0} ou moins."] = "{0} or less was needed.",
        ["Réussite critique"] = "Critical success",
        ["Maladresse"] = "Fumble",
        ["Lance {0} dés. Combien de succès, à partir de {1} ?"] = "Throw {0} dice. How many hits, from {1} up?",
        ["Combien de {0} ?"] = "How many {0}s?",
        ["{0} dés. {1} succès, ramenés à la limite de {2}."] = "{0} dice. {1} hits, brought down to the limit of {2}.",
        ["Un dé."] = "One die.",
        ["{0} dés."] = "{0} dice.",
        ["Complication critique"] = "Critical glitch",
        ["Aucun succès"] = "No hits",
        ["Un succès"] = "One hit",
        ["{0} succès"] = "{0} hits",
        ["{0}, avec une complication"] = "{0}, with a glitch",
        ["Ce dé ne peut pas faire {0}."] = "This die cannot show {0}.",
        ["MJ"] = "GM",
        ["Jet secret"] = "Secret roll",
        ["La fiche a changé. Réessaie."] = "The sheet has changed. Try again.",
        ["Cette campagne n'a pas de système de jeu. Choisis-en un dans l'atelier, puis installe-la de nouveau."] = "This campaign has no game system. Choose one in the workshop, then install it again.",
        ["Cet appareil n'a pas de fiche."] = "This device has no sheet.",
        ["Cette carte n'existe plus."] = "This map no longer exists.",
        ["Cette pièce n'existe plus."] = "This room no longer exists.",
        ["Ce pion n'existe plus."] = "This token no longer exists.",
        ["Cette campagne est en cours. Quitte-la d'abord."] = "This campaign is being played. Leave it first.",
        ["Cette adresse n'est pas valable. Exemple : 192.168.1.20:5090"] = "This address is not valid. Example: 192.168.1.20:5090",
        ["L'atelier ne répond pas. Vérifie son adresse et qu'il est allumé."] = "The workshop is not answering. Check its address and that it is on.",
        ["Cette campagne n'existe pas."] = "This campaign does not exist.",
        ["L'atelier ne sait pas envoyer cette campagne. Il faut peut-être le mettre à jour."] = "The workshop cannot send this campaign. It may need an update.",
        ["Une autre installation est en cours. Attends qu'elle se termine."] = "Another installation is in progress. Wait for it to finish.",
        ["Le transfert s'est arrêté en route. Réessaie."] = "The transfer stopped midway. Try again.",
        ["Impossible d'écrire la campagne. Vérifie qu'il reste de la place sur la table."] = "Cannot write the campaign. Check that there is room left on the table.",
        ["Cette campagne n'est plus sur la table."] = "This campaign is no longer on the table.",
        ["Indique d'abord l'adresse de l'atelier."] = "Enter the address of the workshop first.",
        ["Tu n'as pas de personnage dans cette équipe."] = "You have no character in this team.",
        ["Aucune équipe ne joue en ce moment."] = "No team is playing right now.",
        ["Cette équipe est en train de jouer. Quitte d'abord la partie."] = "This team is playing. Leave the game first.",
        ["Cette note n'existe plus, ou elle est à quelqu'un d'autre."] = "This note no longer exists, or it belongs to someone else.",
        ["Écris d'abord la note."] = "Write the note first.",
        ["Cette note est trop longue ({0} lettres au plus)."] = "This note is too long ({0} letters at most).",
        ["Première équipe"] = "First team",
        ["Personnage"] = "Character",
        ["L'atelier a une copie plus récente de cette équipe, venue d'une autre table. Il l'a gardée."] = "The workshop has a newer copy of this team, from another table. It kept it.",
        ["L'atelier ne sait pas recevoir les équipes. Il faut peut-être le mettre à jour."] = "The workshop cannot receive teams. It may need an update.",
        ["Donne un nom à l'équipe."] = "Give the team a name.",
        ["Cette équipe a déjà {0} personnages."] = "This team already has {0} characters.",
        ["Cette équipe n'est plus sur la table."] = "This team is no longer on the table.",
        ["Ce personnage n'est plus dans l'équipe."] = "This character is no longer in the team.",
        ["Donne un nom au personnage."] = "Give the character a name.",
        ["Ce fichier n'est pas une équipe, ou il est abîmé."] = "This file is not a team, or it is damaged.",
        ["Ce fichier est trop gros ({0} Mo au plus)."] = "This file is too big ({0} MB at most).",
        ["Il y a déjà {0} images et sons ici. Retires-en un d'abord."] = "There are already {0} pictures and sounds here. Remove one first.",
        ["Les images et les sons de l'équipe prennent trop de place. Retires-en d'abord."] = "The pictures and sounds of the team take too much room. Remove some first.",
        ["Donne un nom de {0} lettres au plus."] = "Give a name of {0} letters at most.",
        ["Il y a déjà {0} compteurs. Retires-en un d'abord."] = "There are already {0} counters. Remove one first.",
        ["Le nom d'un compteur a entre 1 et {0} caractères."] = "The name of a counter has between 1 and {0} characters.",
        ["Ce compteur n'existe plus."] = "This counter no longer exists.",
        ["Écris l'adresse comme 192.168.1.50 ou wled-table.local."] = "Write the address like 192.168.1.50 or wled-table.local.",
        ["Aucun WLED ne répond à cette adresse."] = "No WLED answers at this address.",
        ["Il y a déjà {0} lampes. Retires-en une d'abord."] = "There are already {0} lamps. Remove one first.",
        ["Ces rôles ne vont pas ensemble."] = "These roles do not go together.",
        ["Cette lampe ne répond pas."] = "This lamp does not answer.",
        ["Cette image ou ce son n'est plus là."] = "This picture or sound is no longer there.",
        ["Ce fichier n'est ni une image ni un son que la table sait lire."] = "This file is neither a picture nor a sound that the table can read.",
        ["Ce son est à un autre personnage."] = "This sound belongs to another character.",
        ["Le MJ a coupé les sons."] = "The GM has muted the sounds.",
        ["Encore {0} s avant le prochain son."] = "{0} s to go before the next sound.",
        ["Un autre son est en cours. Attends qu'il finisse."] = "Another sound is playing. Wait until it ends.",
        ["L'atelier n'a pas pu garder une image ou un son de l'équipe."] = "The workshop could not keep a picture or a sound of the team.",
        ["Dés : {0}, score : {1}."] = "Dice: {0}, score: {1}.",
        ["Dés : {0}, score : {1}, le tout divisé par {2}."] = "Dice: {0}, score: {1}, all divided by {2}.",
        ["Jet demandé par le MJ."] = "Roll asked for by the GM.",
        ["Raté ({0} succès)"] = "Failure (hits: {0})",
        ["Réussi ({0} succès)"] = "Success (hits: {0})",
        ["Il fallait atteindre {0}."] = "{0} was needed.",
        ["Il fallait {0} succès."] = "Hits needed: {0}.",
    };
}
