using System.Globalization;
using System.Text;

namespace Atelier.Server.Library;

public static class PlainText
{
    /// <summary>Lower case and without accents, to compare what people type.</summary>
    public static string From(string text)
    {
        StringBuilder plain = new(text.Length);
        foreach (char c in text.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                plain.Append(char.ToLowerInvariant(c));
        }
        return plain.ToString();
    }
}
