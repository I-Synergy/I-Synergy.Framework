namespace ISynergy.Framework.UI.Maui.TrimSmokeTests;

/// <summary>
/// Assertions used inside <see cref="SmokeScenario"/> bodies. Each throws <see cref="InvalidOperationException"/> with
/// a message that names the value that was checked.
/// </summary>
public static class SmokeAssert
{
    /// <summary>
    /// Throws unless <paramref name="actual"/> equals <paramref name="expected"/>.
    /// </summary>
    public static void Equal<T>(T expected, T actual, string what)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"{what}: expected '{expected}', got '{actual}'");
    }

    /// <summary>
    /// Throws unless <paramref name="condition"/> is true.
    /// </summary>
    public static void True(bool condition, string what)
    {
        if (!condition)
            throw new InvalidOperationException(what);
    }

    /// <summary>
    /// Returns <paramref name="value"/> or throws when it is null.
    /// </summary>
    public static T NotNull<T>(T? value, string what) where T : class =>
        value ?? throw new InvalidOperationException($"{what}: was null");

    /// <summary>
    /// Returns the value of <paramref name="value"/> or throws when it has no value.
    /// </summary>
    public static T NotNullValue<T>(T? value, string what) where T : struct =>
        value ?? throw new InvalidOperationException($"{what}: was null");
}
