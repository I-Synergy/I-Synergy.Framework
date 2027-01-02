namespace ISynergy.Framework.Notifications.Models;

/// <summary>
/// Compares application versions of one to four numbers. A missing number counts as zero, so 1.2 equals 1.2.0.
/// </summary>
public static class NotificationVersion
{
    /// <summary>
    /// Reads a version.
    /// </summary>
    /// <param name="value">The text, for example <c>3.1</c> or <c>2027.10102.10447</c>.</param>
    /// <param name="version">The version with four numbers.</param>
    /// <returns><see langword="true"/> when the text is a version.</returns>
    public static bool TryParse(string? value, out Version version)
    {
        version = new Version(0, 0, 0, 0);

        var parts = value?.Trim().Split('.');
        if (parts is not { Length: >= 1 and <= 4 })
            return false;

        Span<int> numbers = stackalloc int[4];
        numbers.Clear();

        for (var index = 0; index < parts.Length; index++)
        {
            if (!int.TryParse(parts[index], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out numbers[index]))
                return false;
        }

        version = new Version(numbers[0], numbers[1], numbers[2], numbers[3]);
        return true;
    }

    /// <summary>
    /// Determines whether a version is older than another. A version that cannot be read is not older.
    /// </summary>
    /// <param name="version">The version to judge.</param>
    /// <param name="limit">The version it is compared with.</param>
    /// <returns><see langword="true"/> when <paramref name="version"/> comes before <paramref name="limit"/>.</returns>
    public static bool IsOlder(string? version, string? limit) =>
        TryParse(version, out var left) && TryParse(limit, out var right) && left < right;
}
