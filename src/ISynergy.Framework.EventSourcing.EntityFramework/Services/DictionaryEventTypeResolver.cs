using ISynergy.Framework.EventSourcing.EntityFramework.Abstractions;

namespace ISynergy.Framework.EventSourcing.EntityFramework.Services;

/// <summary>
/// Trim- and Native AOT-safe implementation of <see cref="IEventTypeResolver"/> backed by explicit maps.
/// It performs no reflection: the maps are built by the caller, either directly or by the registration methods of
/// <c>AddEventSourcingEntityFramework</c>.
/// </summary>
/// <remarks>
/// <para>
/// Two kinds of name are kept apart. <em>Read names</em> are every name <see cref="Resolve"/> accepts; one type may
/// have several. A <em>write name</em> is the single name <see cref="GetTypeName"/> stores for a type. A write name
/// is always one of the read names of that type.
/// </para>
/// <para>
/// The single-map constructor treats each key as both a read name and the write name. It requires that a type is
/// registered under one key only, because otherwise the write name would be ambiguous.
/// </para>
/// <code>
/// new DictionaryEventTypeResolver(new Dictionary&lt;string, Type&gt;
/// {
///     [nameof(OrderPlaced)]    = typeof(OrderPlaced),
///     [nameof(OrderShipped)]   = typeof(OrderShipped),
/// });
/// </code>
/// </remarks>
public sealed class DictionaryEventTypeResolver : IEventTypeResolver
{
    private readonly IReadOnlyDictionary<string, Type> _readNames;
    private readonly IReadOnlyDictionary<Type, string> _writeNames;
    private readonly IReadOnlyDictionary<Type, string[]> _namesByType;

    /// <summary>
    /// Initializes a new instance of <see cref="DictionaryEventTypeResolver"/>. Every key is a read name and the write
    /// name of its type.
    /// </summary>
    /// <param name="typeMap">Maps stored event type names to CLR types.</param>
    /// <exception cref="ArgumentException">A type is registered under more than one key.</exception>
    public DictionaryEventTypeResolver(IReadOnlyDictionary<string, Type> typeMap)
        : this(typeMap, WriteNamesFromKeys(typeMap))
    {
    }

    /// <summary>
    /// Initializes a new instance of <see cref="DictionaryEventTypeResolver"/> with separate read names and write names.
    /// </summary>
    /// <param name="readNames">Every name that <see cref="Resolve"/> accepts, mapped to its CLR type.</param>
    /// <param name="writeNames">The name <see cref="GetTypeName"/> writes for each type. Each value must be a read name of that type.</param>
    /// <exception cref="ArgumentException">A write name is not a read name of its type.</exception>
    public DictionaryEventTypeResolver(
        IReadOnlyDictionary<string, Type> readNames,
        IReadOnlyDictionary<Type, string> writeNames)
    {
        ArgumentNullException.ThrowIfNull(readNames);
        ArgumentNullException.ThrowIfNull(writeNames);

        foreach (var (type, writeName) in writeNames)
        {
            if (!readNames.TryGetValue(writeName, out var readType) || readType != type)
                throw new ArgumentException(
                    $"The write name '{writeName}' of '{type.FullName}' must be a read name of that type.",
                    nameof(writeNames));
        }

        _readNames = readNames;
        _writeNames = writeNames;
        _namesByType = readNames
            .GroupBy(pair => pair.Value, pair => pair.Key)
            .ToDictionary(group => group.Key, group => group.ToArray());
    }

    /// <inheritdoc />
    public Type? Resolve(string eventTypeName) =>
        _readNames.TryGetValue(eventTypeName, out var type) ? type : null;

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">
    /// <paramref name="eventType"/> has no write name. Storing it would write a name that cannot be read back.
    /// </exception>
    public string GetTypeName(Type eventType) =>
        _writeNames.TryGetValue(eventType, out var name)
            ? name
            : throw new InvalidOperationException(
                $"Event type '{eventType.FullName}' is not registered with this resolver and cannot be stored.");

    /// <inheritdoc />
    public IReadOnlyList<string> GetTypeNames(Type eventType)
    {
        // The write name is always one of the read names of its type, so it is listed first and not repeated.
        var writeName = GetTypeName(eventType);
        return [writeName, .. _namesByType[eventType].Where(name => !string.Equals(name, writeName, StringComparison.Ordinal))];
    }

    private static IReadOnlyDictionary<Type, string> WriteNamesFromKeys(IReadOnlyDictionary<string, Type> typeMap)
    {
        ArgumentNullException.ThrowIfNull(typeMap);

        var writeNames = new Dictionary<Type, string>();
        foreach (var (name, type) in typeMap)
        {
            if (writeNames.TryGetValue(type, out var existing))
                throw new ArgumentException(
                    $"Event type '{type.FullName}' is registered under both '{existing}' and '{name}'. " +
                    "Use the constructor that takes explicit write names.",
                    nameof(typeMap));

            writeNames.Add(type, name);
        }

        return writeNames;
    }
}
