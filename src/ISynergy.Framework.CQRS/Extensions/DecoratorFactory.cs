using Microsoft.Extensions.DependencyInjection;

namespace ISynergy.Framework.CQRS.Extensions;

/// <summary>
/// Creates a decorated handler from the inner handler that the container owns under <see cref="InnerKey"/>.
/// The class marks the decorated registration, so applying the same decorator again can tell it is already there.
/// </summary>
internal sealed class DecoratorFactory(Type serviceType, Type decoratorType, object innerKey)
{
    /// <summary>
    /// Gets the decorator type this registration applies.
    /// </summary>
    public Type DecoratorType { get; } = decoratorType;

    /// <summary>
    /// Gets the key of the inner handler registration.
    /// </summary>
    public object InnerKey { get; } = innerKey;

    /// <summary>
    /// Resolves the inner handler from the container and wraps it.
    /// </summary>
    /// <param name="serviceProvider">The service provider.</param>
    /// <returns>The decorated handler.</returns>
    public object Create(IServiceProvider serviceProvider)
    {
        var inner = serviceProvider.GetRequiredKeyedService(serviceType, InnerKey);
        return ActivatorUtilities.CreateInstance(serviceProvider, DecoratorType, inner);
    }
}
