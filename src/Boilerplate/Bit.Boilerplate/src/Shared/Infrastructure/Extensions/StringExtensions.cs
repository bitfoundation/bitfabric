using System.Text;

namespace System;

public static class StringExtensions
{
    /// <summary>
    /// What a name is searched by, so it is found however it is typed: small letters without accents or half-spaces, and
    /// one form of the letters that Arabic and Persian keyboards type differently.
    /// </summary>
    public static string ToSearchText(this string text)
    {
        StringBuilder result = new(text.Length);

        foreach (var letter in text.Normalize(NormalizationForm.FormD))
        {
            if (letter is '\u00AD' or (>= '\u0300' and <= '\u036F') or '\u0640' or (>= '\u064B' and <= '\u065F') or '\u0670' or (>= '\u200B' and <= '\u200F'))
                continue; // Accents, vowel marks, the Arabic stretched line and the letters nobody sees, the half-space among them.

            result.Append(letter switch
            {
                '\u064A' or '\u0649' => '\u06CC', // The Arabic yeh as the Persian one
                '\u0643' => '\u06A9', // The Arabic kaf as the Persian one
                '\u0131' => 'i', // The Turkish dotless i
                _ => char.ToLowerInvariant(letter)
            });
        }

        return result.ToString();
    }
}
