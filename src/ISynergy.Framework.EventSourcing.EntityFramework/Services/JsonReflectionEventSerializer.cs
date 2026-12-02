using System.Diagnostics.CodeAnalysis;
using ISynergy.Framework.EventSourcing.Abstractions.Events;
using ISynergy.Framework.EventSourcing.EntityFramework.Abstractions;
using System.Text.Json;

namespace ISynergy.Framework.EventSourcing.EntityFramework.Services;

/// <summary>
/// Reflection-based implementation of <see cref="IEventSerializer"/> using
/// <see cref="JsonSerializer"/> with runtime type information.
/// </summary>
/// <remarks>
/// This is the default implementation registered by
/// <see cref="ISynergy.Framework.EventSourcing.EntityFramework.Extensions.ServiceCollectionExtensions.AddEventSourcingEntityFramework(Microsoft.Extensions.DependencyInjection.IServiceCollection, System.Action{Microsoft.EntityFrameworkCore.DbContextOptionsBuilder})"/>.
/// For AOT/trim-safe scenarios use
/// <see cref="JsonSourceGeneratedEventSerializer"/> instead.
/// </remarks>
public sealed class JsonReflectionEventSerializer : IEventSerializer
{
    private static readonly JsonSerializerOptions s_options = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false
    };

    /// <inheritdoc />
    /// <summary>
    /// Initializes a new instance of the <see cref="JsonReflectionEventSerializer"/> class.
    /// </summary>
    [RequiresUnreferencedCode("Serializes events with the reflection-based System.Text.Json resolver; use JsonSourceGeneratedEventSerializer when trimming.")]
    [RequiresDynamicCode("Serializes events with the reflection-based System.Text.Json resolver; use JsonSourceGeneratedEventSerializer when publishing with Native AOT.")]
    public JsonReflectionEventSerializer()
    {
    }

    /// <inheritdoc />
    [UnconditionalSuppressMessage("Trimming", "IL2026:RequiresUnreferencedCode", Justification = "The instance can only be created through the annotated constructor, which already carries this requirement; the members implement an interface and cannot carry the attributes themselves.")]
    [UnconditionalSuppressMessage("AOT", "IL3050:RequiresDynamicCode", Justification = "The instance can only be created through the annotated constructor, which already carries this requirement; the members implement an interface and cannot carry the attributes themselves.")]
    public string Serialize(IDomainEvent @event) =>
        JsonSerializer.Serialize((object)@event, @event.GetType(), s_options);

    /// <inheritdoc />
    /// <inheritdoc />
    [UnconditionalSuppressMessage("Trimming", "IL2026:RequiresUnreferencedCode", Justification = "The instance can only be created through the annotated constructor, which already carries this requirement; the members implement an interface and cannot carry the attributes themselves.")]
    [UnconditionalSuppressMessage("AOT", "IL3050:RequiresDynamicCode", Justification = "The instance can only be created through the annotated constructor, which already carries this requirement; the members implement an interface and cannot carry the attributes themselves.")]
    public IDomainEvent? Deserialize(string data, Type type) =>
        JsonSerializer.Deserialize(data, type, s_options) as IDomainEvent;
}
