using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Globalization;

namespace ISynergy.Framework.Core.Extensions;

/// <summary>
/// Reflection-free configuration binding for trimmed and Native AOT applications.
/// </summary>
/// <remarks>
/// <para>
/// <c>IConfiguration.Bind</c>, <c>GetValue&lt;T&gt;</c> and <c>Configure&lt;TOptions&gt;(IConfiguration)</c> inspect the
/// target type with reflection, which the trimmer cannot follow (properties are silently left at their defaults).
/// These helpers read each value through the <see cref="IConfiguration"/> string indexer instead and convert it with
/// statically dispatched <see cref="IParsable{TSelf}"/> / <see cref="Enum.TryParse{TEnum}(string?, bool, out TEnum)"/>.
/// </para>
/// <para>
/// Semantics follow <c>Bind</c>: a key that is absent keeps the <c>fallback</c> (the property's current value), key
/// lookup is case-insensitive, numbers are parsed with the invariant culture, and a value that cannot be converted
/// throws <see cref="InvalidOperationException"/>. Unlike <c>Bind</c>, an empty value for a non-string type keeps the
/// fallback instead of throwing, and arrays are replaced rather than appended to.
/// </para>
/// </remarks>
public static class ConfigurationBindingExtensions
{
    /// <summary>
    /// Reads a string value.
    /// </summary>
    /// <param name="configuration">The configuration (usually a section).</param>
    /// <param name="key">The key, relative to <paramref name="configuration"/>.</param>
    /// <param name="fallback">The value to use when the key is absent.</param>
    /// <returns>The configured value, or <paramref name="fallback"/>.</returns>
    public static string GetString(this IConfiguration configuration, string key, string fallback) =>
        configuration[key] ?? fallback;

    /// <summary>
    /// Reads an optional string value.
    /// </summary>
    /// <param name="configuration">The configuration (usually a section).</param>
    /// <param name="key">The key, relative to <paramref name="configuration"/>.</param>
    /// <param name="fallback">The value to use when the key is absent.</param>
    /// <returns>The configured value, or <paramref name="fallback"/>.</returns>
    public static string? GetNullableString(this IConfiguration configuration, string key, string? fallback = null) =>
        configuration[key] ?? fallback;

    /// <summary>
    /// Reads a value of a type that implements <see cref="IParsable{TSelf}"/>, such as <see cref="int"/>,
    /// <see cref="bool"/>, <see cref="double"/> or <see cref="TimeSpan"/>.
    /// </summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="configuration">The configuration (usually a section).</param>
    /// <param name="key">The key, relative to <paramref name="configuration"/>.</param>
    /// <param name="fallback">The value to use when the key is absent or empty.</param>
    /// <returns>The configured value, or <paramref name="fallback"/>.</returns>
    /// <exception cref="InvalidOperationException">The value cannot be converted to <typeparamref name="T"/>.</exception>
    public static T GetParsable<T>(this IConfiguration configuration, string key, T fallback)
        where T : IParsable<T>
    {
        var text = configuration[key];

        if (string.IsNullOrEmpty(text))
            return fallback;

        return T.TryParse(text, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw ConversionFailed(configuration, key, typeof(T));
    }

    /// <summary>
    /// Reads an optional value of a type that implements <see cref="IParsable{TSelf}"/>.
    /// </summary>
    /// <typeparam name="T">The value type.</typeparam>
    /// <param name="configuration">The configuration (usually a section).</param>
    /// <param name="key">The key, relative to <paramref name="configuration"/>.</param>
    /// <param name="fallback">The value to use when the key is absent or empty.</param>
    /// <returns>The configured value, or <paramref name="fallback"/>.</returns>
    /// <exception cref="InvalidOperationException">The value cannot be converted to <typeparamref name="T"/>.</exception>
    public static T? GetNullableParsable<T>(this IConfiguration configuration, string key, T? fallback)
        where T : struct, IParsable<T>
    {
        var text = configuration[key];

        if (string.IsNullOrEmpty(text))
            return fallback;

        return T.TryParse(text, CultureInfo.InvariantCulture, out var value)
            ? value
            : throw ConversionFailed(configuration, key, typeof(T));
    }

    /// <summary>
    /// Reads an enum value by name (case-insensitive), or by number. Comma-separated names are accepted for flags.
    /// </summary>
    /// <typeparam name="TEnum">The enum type.</typeparam>
    /// <param name="configuration">The configuration (usually a section).</param>
    /// <param name="key">The key, relative to <paramref name="configuration"/>.</param>
    /// <param name="fallback">The value to use when the key is absent or empty.</param>
    /// <returns>The configured value, or <paramref name="fallback"/>.</returns>
    /// <exception cref="InvalidOperationException">The value is not a member of <typeparamref name="TEnum"/>.</exception>
    public static TEnum GetEnum<TEnum>(this IConfiguration configuration, string key, TEnum fallback)
        where TEnum : struct, Enum
    {
        var text = configuration[key];

        if (string.IsNullOrEmpty(text))
            return fallback;

        return Enum.TryParse<TEnum>(text, ignoreCase: true, out var value)
            ? value
            : throw ConversionFailed(configuration, key, typeof(TEnum));
    }

    /// <summary>
    /// Reads a list of strings stored as indexed child keys (<c>Key:0</c>, <c>Key:1</c>, ...).
    /// </summary>
    /// <param name="configuration">The configuration (usually a section).</param>
    /// <param name="key">The key of the list section, relative to <paramref name="configuration"/>.</param>
    /// <param name="fallback">The value to use when the list has no entries.</param>
    /// <returns>The configured entries, or <paramref name="fallback"/>.</returns>
    public static string[] GetStringArray(this IConfiguration configuration, string key, string[] fallback)
    {
        var values = configuration.GetSection(key)
            .GetChildren()
            .Select(child => child.Value)
            .Where(value => value is not null)
            .Select(value => value!)
            .ToArray();

        return values.Length == 0 ? fallback : values;
    }

    /// <summary>
    /// Registers <typeparamref name="TOptions"/> and populates it with a hand-written, reflection-free binder.
    /// </summary>
    /// <typeparam name="TOptions">The options type.</typeparam>
    /// <param name="services">The service collection.</param>
    /// <param name="section">The configuration section that holds the options.</param>
    /// <param name="bind">
    /// Copies the values of the section onto the options instance. Use the <c>Get*</c> helpers and pass the property's
    /// current value as the fallback so that absent keys keep their defaults.
    /// </param>
    /// <param name="watchChanges">
    /// <c>true</c> to also register a change-token source for the section, so that <see cref="IOptionsMonitor{TOptions}"/>
    /// observes configuration reloads (this is what <c>Configure&lt;TOptions&gt;(IConfiguration)</c> does).
    /// </param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection ConfigureFromSection<TOptions>(
        this IServiceCollection services,
        IConfiguration section,
        Action<TOptions, IConfiguration> bind,
        bool watchChanges = false)
        where TOptions : class
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(section);
        ArgumentNullException.ThrowIfNull(bind);

        services.Configure<TOptions>(options => bind(options, section));

        if (watchChanges)
            services.AddSingleton<IOptionsChangeTokenSource<TOptions>>(
                new ConfigurationChangeTokenSource<TOptions>(Microsoft.Extensions.Options.Options.DefaultName, section));

        return services;
    }

    private static InvalidOperationException ConversionFailed(IConfiguration configuration, string key, Type type)
    {
        var path = configuration is IConfigurationSection section ? $"{section.Path}:{key}" : key;
        return new InvalidOperationException($"Failed to convert the configuration value at '{path}' to type '{type}'.");
    }
}
