using Microsoft.Maui.Controls.Internals;
using Microsoft.Maui.Converters;
using Microsoft.Maui.Graphics.Converters;
using System.Globalization;

namespace ISynergy.Framework.UI.Utilities;

#nullable enable

public static class ResourceUtility
{
    private static T? GetResource<T>(ResourceDictionary resources, object? resource)
    {
        //Check resource type
        switch (resource)
        {
            case OnPlatform<T> value:
                //Get return type platform specific resource
                return GetResource<T>(resources, value.Platforms?.FirstOrDefault(p => p.Platform.Contains($"{DeviceInfo.Platform}"))?.Value);

            case OnIdiomExtension value:
                //Get idiom specific resource
                return GetResource<T>(resources, ResolveOnIdiom(value.Default, value.Desktop, value.Phone, value.Tablet, value.TV, value.Watch));

            case OnIdiom<T> value:
                //Get return type idiom specific resource
                return ResolveOnIdiom(value.Default, value.Desktop, value.Phone, value.Tablet, value.TV, value.Watch);

            case DynamicResource value:
                //Get dynamic resource
                return resources.FindResource<T>(value.Key);

            case string value:
                return ConvertFromString<T>(value);

            case T value:
                //Return found resource value
                return value;

            default:
                //Return default resource value
                return default;
        }
    }

    /// <summary>
    /// Selects the value matching the current device idiom, defaulting to <paramref name="defaultValue"/>.
    /// </summary>
    private static T ResolveOnIdiom<T>(T defaultValue, T desktop, T phone, T tablet, T tv, T watch)
    {
        var idiom = DeviceInfo.Idiom;

        if (idiom == DeviceIdiom.Desktop) return desktop;
        if (idiom == DeviceIdiom.Phone) return phone;
        if (idiom == DeviceIdiom.Tablet) return tablet;
        if (idiom == DeviceIdiom.TV) return tv;
        if (idiom == DeviceIdiom.Watch) return watch;

        return defaultValue;
    }

    /// <summary>
    /// Attempts to convert a string resource value to <typeparamref name="T"/>, returning default on failure.
    /// </summary>
    /// <remarks>
    /// Trim-safe: the supported targets are converted explicitly instead of looking up a type converter by reflection.
    /// Supported are <see cref="string"/>, enums, the <see cref="IConvertible"/> primitives, <see cref="Guid"/>,
    /// <see cref="TimeSpan"/>, <see cref="Uri"/>, <see cref="Color"/>, <see cref="Thickness"/>, <see cref="CornerRadius"/>
    /// and the nullable forms of the value types. Any other type yields default.
    /// </remarks>
    private static T? ConvertFromString<T>(string value)
    {
        try
        {
            var target = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
            return TryConvert(value, target) is T converted ? converted : default;
        }
        catch
        {
            return default;
        }
    }

    private static object? TryConvert(string value, Type target)
    {
        if (target == typeof(string))
            return value;

        if (target.IsEnum)
            return Enum.TryParse(target, value, ignoreCase: true, out var member) ? member : null;

        // The three groups are disjoint, and a type of one group yields null from the others.
        return TryConvertMauiType(value, target)
            ?? TryConvertSystemType(value, target)
            ?? ConvertPrimitive(value, target);
    }

    private static object? TryConvertMauiType(string value, Type target)
    {
        if (target == typeof(Color))
            return new ColorTypeConverter().ConvertFromString(null, CultureInfo.InvariantCulture, value);

        if (target == typeof(Thickness))
            return new ThicknessTypeConverter().ConvertFromString(null, CultureInfo.InvariantCulture, value);

        if (target == typeof(CornerRadius))
            return new CornerRadiusTypeConverter().ConvertFromString(null, CultureInfo.InvariantCulture, value);

        return null;
    }

    private static object? TryConvertSystemType(string value, Type target)
    {
        if (target == typeof(Guid))
            return Guid.TryParse(value, out var guid) ? guid : null;

        if (target == typeof(TimeSpan))
            return TimeSpan.TryParse(value, CultureInfo.CurrentCulture, out var span) ? span : null;

        if (target == typeof(Uri))
            return Uri.TryCreate(value, UriKind.RelativeOrAbsolute, out var uri) ? uri : null;

        return null;
    }

    // Numbers, booleans, characters and dates. The current culture is what the type converters used.
    private static object? ConvertPrimitive(string value, Type target) =>
        typeof(IConvertible).IsAssignableFrom(target)
            ? System.Convert.ChangeType(value.Trim(), target, CultureInfo.CurrentCulture)
            : null;

    public static T? FindResource<T>(this ResourceDictionary resources, string resourceKey)
    {
        //Verify parameter
        if (string.IsNullOrWhiteSpace(resourceKey))
            return default;

        //Attempt to find resource
        if (resources.TryGetValue(resourceKey, out var resource))
            //Get resource
            return GetResource<T>(resources, resource);
        else
            //If nothing found, return default
            return default;
    }

    public static T? FindResource<T>(string resourceKey)
    {
        //Verify Current Application
        if (Application.Current is not null)
            //Attempt to find resource
            return Application.Current.Resources.FindResource<T>(resourceKey);
        else
            //If nothing found, return default
            return default;
    }
}
