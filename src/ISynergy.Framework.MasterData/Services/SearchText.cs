using System.Collections.Frozen;
using System.Globalization;
using System.Text;

namespace ISynergy.Framework.MasterData.Services;

/// <summary>
/// Folds text for searching: lower case, without diacritics. It uses a table instead of Unicode normalization, so it
/// behaves the same with and without ICU, in an invariant-globalization application and under Native AOT.
/// </summary>
internal static class SearchText
{
    /// <summary>Each entry starts with the folded letter, followed by the letters that fold to it.</summary>
    private static readonly string[] Groups =
    [
        "aàáâãäåāăąǎ", "cçćĉċč", "dďđð", "eèéêëēĕėęě", "gĝğġģ", "hĥħ", "iìíîïĩīĭįıǐ", "jĵ", "kķ", "lĺļľŀł",
        "nñńņňŉ", "oòóôõöøōŏőǒ", "rŕŗř", "sśŝşš", "tţťŧþ", "uùúûüũūŭůűųǔ", "wŵ", "yýÿŷ", "zźżž",
    ];

    private static readonly FrozenDictionary<char, string> Map = Build();

    /// <summary>Folds a value for comparison.</summary>
    /// <param name="value">The text, which may be <c>null</c>.</param>
    /// <returns>The text in lower case without diacritics; empty for <c>null</c>.</returns>
    internal static string Fold(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length);

        foreach (var character in value)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            var lower = char.ToLowerInvariant(character);

            if (Map.TryGetValue(lower, out var folded))
            {
                builder.Append(folded);
            }
            else
            {
                builder.Append(lower);
            }
        }

        return builder.ToString();
    }

    private static FrozenDictionary<char, string> Build()
    {
        var map = new Dictionary<char, string>
        {
            ['ß'] = "ss",
            ['æ'] = "ae",
            ['œ'] = "oe",
            ['ʻ'] = "'",
            ['ʼ'] = "'",
            ['‘'] = "'",
            ['’'] = "'",
        };

        foreach (var group in Groups)
        {
            for (var i = 1; i < group.Length; i++)
            {
                map[group[i]] = group[0].ToString();
            }
        }

        return map.ToFrozenDictionary();
    }
}
