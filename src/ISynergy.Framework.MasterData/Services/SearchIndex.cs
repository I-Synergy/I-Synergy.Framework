namespace ISynergy.Framework.MasterData.Services;

/// <summary>
/// A fixed search index over a list of items. The searchable text of every item is folded once, when the index is built.
/// </summary>
/// <typeparam name="T">The type of the items.</typeparam>
internal sealed class SearchIndex<T>
    where T : class
{
    private const int RankCode = 0;
    private const int RankName = 1;
    private const int RankPrefix = 2;
    private const int RankWord = 3;
    private const int RankContains = 4;

    private readonly Entry[] _entries;

    /// <summary>Builds the index.</summary>
    /// <param name="items">The items.</param>
    /// <param name="codes">The codes of an item, matched as a whole.</param>
    /// <param name="names">The names of an item, matched as a whole, as a prefix, at the start of a word or anywhere.</param>
    /// <param name="sortKey">The key that orders items of equal rank.</param>
    internal SearchIndex(IEnumerable<T> items, Func<T, string[]> codes, Func<T, string[]> names, Func<T, string> sortKey)
    {
        _entries = items
            .Select(item => new Entry(
                item,
                codes(item).Select(SearchText.Fold).ToArray(),
                names(item).Select(SearchText.Fold).Where(name => name.Length > 0).ToArray(),
                SearchText.Fold(sortKey(item))))
            .ToArray();
    }

    /// <summary>Finds the items that match a text.</summary>
    /// <param name="text">The text; case and diacritics are ignored and surrounding white space is trimmed.</param>
    /// <returns>The matches, best match first and alphabetical within a rank; empty for a blank text.</returns>
    internal IReadOnlyList<T> Search(string? text)
    {
        var query = SearchText.Fold(text).Trim();

        if (query.Length == 0)
        {
            return [];
        }

        return _entries
            .Select(entry => (entry, rank: Rank(entry, query)))
            .Where(match => match.rank >= 0)
            .OrderBy(match => match.rank)
            .ThenBy(match => match.entry.SortKey, StringComparer.Ordinal)
            .Select(match => match.entry.Item)
            .ToArray();
    }

    private static int Rank(Entry entry, string query)
    {
        if (entry.Codes.Contains(query, StringComparer.Ordinal))
        {
            return RankCode;
        }

        var best = -1;

        foreach (var name in entry.Names)
        {
            var rank = RankOfName(name, query);

            if (rank >= 0 && (best < 0 || rank < best))
            {
                best = rank;
            }
        }

        return best;
    }

    private static int RankOfName(string name, string query)
    {
        if (name == query)
        {
            return RankName;
        }

        var best = -1;
        var index = name.IndexOf(query, StringComparison.Ordinal);

        while (index >= 0)
        {
            var rank = RankContains;

            if (index == 0)
            {
                rank = RankPrefix;
            }
            else if (!char.IsLetterOrDigit(name[index - 1]))
            {
                rank = RankWord;
            }

            if (best < 0 || rank < best)
            {
                best = rank;
            }

            index = name.IndexOf(query, index + 1, StringComparison.Ordinal);
        }

        return best;
    }

    private sealed record Entry(T Item, string[] Codes, string[] Names, string SortKey);
}
