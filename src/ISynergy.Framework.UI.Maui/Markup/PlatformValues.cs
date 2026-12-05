namespace ISynergy.Framework.UI.Markup;

/// <summary>
/// Layout values that differ per platform, referenced from XAML with <c>x:Static</c>.
/// </summary>
/// <remarks>
/// The <c>{OnPlatform}</c> markup extension is not trim-safe: the trimmer removes it. <c>x:Static</c> is compiled into
/// a direct property read, so it needs no markup extension, no type conversion and no reflection.
/// </remarks>
internal static class PlatformValues
{
    /// <summary>Width and height of the image browser's tool buttons.</summary>
    public static double ImageButtonSize => For(DeviceInfo.Platform, DevicePlatform.WinUI, 32d, 50d);

    /// <summary>Size of the icon inside an image browser tool button.</summary>
    public static double ImageButtonIconSize => For(DeviceInfo.Platform, DevicePlatform.WinUI, 18d, 32d);

    /// <summary>Width of the content of the note and selection dialog windows.</summary>
    public static double DialogContentWidth => For(DeviceInfo.Platform, DevicePlatform.WinUI, 600d, 400d);

    /// <summary><c>true</c> on Windows.</summary>
    public static bool IsWinUI => For(DeviceInfo.Platform, DevicePlatform.WinUI, true, false);

    /// <summary><c>true</c> on Mac Catalyst.</summary>
    public static bool IsMacCatalyst => For(DeviceInfo.Platform, DevicePlatform.MacCatalyst, true, false);

    /// <summary>
    /// Selects <paramref name="value"/> when <paramref name="current"/> is <paramref name="match"/>, otherwise
    /// <paramref name="fallback"/>.
    /// </summary>
    internal static T For<T>(DevicePlatform current, DevicePlatform match, T value, T fallback) =>
        current == match ? value : fallback;
}
