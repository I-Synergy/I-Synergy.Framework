using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Attributes;
using System.Reflection;

namespace ISynergy.Framework.Core.Base;

/// <summary>
/// Identity and change-detection rules shared by <see cref="ObservableClass"/> and <see cref="Property{T}"/>.
/// </summary>
/// <remarks>
/// The identity property is read from the runtime type through <see cref="IObservableClass"/>, which carries
/// <c>DynamicallyAccessedMembers(PublicProperties)</c>, so no trim suppression is needed.
/// </remarks>
internal static class ObservableIdentity
{
    /// <summary>
    /// Finds the property marked with <see cref="IdentityAttribute"/> on the runtime type of <paramref name="owner"/>.
    /// </summary>
    /// <param name="owner">The observable instance.</param>
    /// <returns>The identity property, or <c>null</c> when the type has none.</returns>
    internal static PropertyInfo? FindIdentityProperty(IObservableClass owner) =>
        owner.GetType()
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .FirstOrDefault(property => property.IsDefined(typeof(IdentityAttribute)));

    /// <summary>
    /// Determines whether an identity value marks an instance as not saved yet: <c>null</c>, the zero value of a
    /// built-in integral type, or <see cref="Guid.Empty"/>.
    /// </summary>
    /// <param name="value">The identity value.</param>
    /// <returns><c>true</c> when the identity is transient; otherwise, <c>false</c>.</returns>
    internal static bool IsTransient(object? value) => value switch
    {
        null => true,
        Guid guid => guid == Guid.Empty,
        byte number => number == 0,
        sbyte number => number == 0,
        short number => number == 0,
        ushort number => number == 0,
        int number => number == 0,
        uint number => number == 0,
        long number => number == 0,
        ulong number => number == 0,
        nint number => number == 0,
        nuint number => number == 0,
        _ => false,
    };

    /// <summary>
    /// Decides whether a property value is unchanged when it is assigned.
    /// </summary>
    /// <param name="left">The stored value.</param>
    /// <param name="right">The assigned value.</param>
    /// <returns>
    /// For observable instances, reference equality: assigning a different instance that has the same identity is
    /// still a change. For all other values, <see cref="object.Equals(object, object)"/>.
    /// </returns>
    internal static bool AreSame(object? left, object? right) =>
        left is IObservableClass || right is IObservableClass
            ? ReferenceEquals(left, right)
            : Equals(left, right);
}
