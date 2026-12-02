using ISynergy.Framework.EventSourcing.Aggregates;
using ISynergy.Framework.EventSourcing.Storage.Abstractions;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace ISynergy.Framework.EventSourcing.Storage.Services;

/// <summary>
/// <see cref="IAggregateFactory"/> that discovers aggregate types by scanning the loaded assemblies.
/// </summary>
/// <remarks>
/// Not trim-compatible: types the application does not otherwise reference may already have been removed, and
/// the aggregates are instantiated by reflection. Use <see cref="DictionaryAggregateFactory"/> when trimming or
/// publishing with Native AOT.
/// </remarks>
public sealed class ReflectionAggregateFactory : IAggregateFactory
{
    private const string Invariant =
        "The instance can only be created through the annotated constructor, which already carries this requirement; " +
        "the members implement an interface and cannot carry the attributes themselves.";

    /// <summary>
    /// Caches the aggregate type resolved from a stream type name. Resolution scans the loaded
    /// assemblies, so the outcome (including a not-found <c>null</c>) is cached to avoid repeating the
    /// scan for every archived stream.
    /// </summary>
    private static readonly ConcurrentDictionary<string, Type?> _aggregateTypeCache = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="ReflectionAggregateFactory"/> class.
    /// </summary>
    [RequiresUnreferencedCode("Scans the loaded assemblies for aggregate types and instantiates them by reflection; not trim-compatible. Use DictionaryAggregateFactory instead under NativeAOT/trimming.")]
    public ReflectionAggregateFactory()
    {
    }

    /// <inheritdoc />
    [UnconditionalSuppressMessage("Trimming", "IL2026:RequiresUnreferencedCode", Justification = Invariant)]
    [UnconditionalSuppressMessage("Trimming", "IL2072:UnrecognizedReflectionPattern", Justification = Invariant)]
    public AggregateRoot<Guid>? Create(string aggregateTypeName)
    {
        var type = _aggregateTypeCache.GetOrAdd(aggregateTypeName, static name => ResolveAggregateType(name));

        if (type is null)
            return null;

        return Activator.CreateInstance(type) as AggregateRoot<Guid>;
    }

    /// <summary>
    /// Resolves a concrete <see cref="AggregateRoot{TId}"/> type from a stream type name by scanning the
    /// loaded assemblies. When several aggregates share the short name the match is chosen
    /// deterministically (ordinal order of the full name) and the ambiguity is surfaced via trace,
    /// rather than depending on assembly load order.
    /// </summary>
    [RequiresUnreferencedCode("Scans the loaded assemblies.")]
    private static Type? ResolveAggregateType(string aggregateTypeName)
    {
        var matches = AppDomain.CurrentDomain.GetAssemblies()
            .SelectMany(GetLoadableTypes)
            .Where(t => t.Name == aggregateTypeName
                && !t.IsAbstract
                && typeof(AggregateRoot<Guid>).IsAssignableFrom(t))
            .OrderBy(t => t.FullName, StringComparer.Ordinal)
            .ToList();

        if (matches.Count == 0)
            return null;

        if (matches.Count > 1)
        {
            System.Diagnostics.Trace.WriteLine(
                $"ReflectionAggregateFactory: aggregate type name '{aggregateTypeName}' is ambiguous ({matches.Count} matches); " +
                $"using '{matches[0].FullName}'.");
        }

        return matches[0];
    }

    /// <summary>
    /// Gets the loadable types of an assembly, tolerating assemblies whose types cannot all be loaded.
    /// </summary>
    [RequiresUnreferencedCode("Enumerates the types of an assembly.")]
    private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.WriteLine($"ReflectionAggregateFactory could not enumerate types in '{assembly.FullName}': {ex}");
            return [];
        }
    }
}
