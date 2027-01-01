namespace Atelier.Server.Data;

public static class TextRules
{
    public const int NameLength = 200;
    public const int TextLength = 200_000;

    /// <summary>Returns the reason for the refusal, or null when everything fits.</summary>
    public static string? Check(string name, params ReadOnlySpan<string> texts)
    {
        if (string.IsNullOrWhiteSpace(name))
            return Texts.Say($"Le nom est vide.");
        if (name.Length > NameLength)
            return Texts.Say($"Le nom dépasse {NameLength} caractères.");
        foreach (string text in texts)
        {
            if (text.Length > TextLength)
                return Texts.Say($"Un texte dépasse {TextLength} caractères.");
        }
        return null;
    }
}
