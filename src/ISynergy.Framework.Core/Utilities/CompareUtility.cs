using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Extensions;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.Core.Utilities;

/// <summary>
/// Class CompareUtility.
/// </summary>
public static class CompareUtility
{
    /// <summary>
    /// Compares the object.
    /// </summary>
    /// <param name="source">The source.</param>
    /// <param name="destination">The destination.</param>
    /// <returns>List&lt;System.String&gt;.</returns>
    [RequiresUnreferencedCode("Enumerates the runtime type's properties by reflection; they may be trimmed.")]
    public static List<string> CompareObject(object source, object destination)
    {
        var oType = source.GetType();

        return (from oProperty in oType.GetProperties().EnsureNotNull() let oOldValue = oProperty.GetValue(source, null) let oNewValue = oProperty.GetValue(destination, null) where !ValuesEqual(oOldValue, oNewValue) let sOldValue = oOldValue is null ? "null" : oOldValue.ToString() let sNewValue = oNewValue is null ? "null" : oNewValue.ToString() select "Property " + oProperty.Name + " was: " + sOldValue + "; is: " + sNewValue).ToList();
    }

    /// <summary>
    /// Compares two property values. Observable values are compared by their property values, as before the
    /// identity-based <c>Equals</c> was introduced; everything else uses <see cref="object.Equals(object, object)"/>.
    /// </summary>
    private static bool ValuesEqual(object? left, object? right) =>
        left is IObservableClass leftObservable && right is IObservableClass rightObservable
            ? leftObservable.HasEqualValues(rightObservable)
            : Equals(left, right);

    /// <summary>
    /// Compares the specified operation.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="operation">The operation.</param>
    /// <param name="value1">The value1.</param>
    /// <param name="value2">The value2.</param>
    /// <returns><c>true</c> when the comparison of <paramref name="value1"/> and <paramref name="value2"/> by <paramref name="operation"/> holds; otherwise, <c>false</c>.</returns>
    public static bool Compare<T>(string operation, T value1, T value2) where T : IComparable
    {
        return operation switch
        {
            "==" => value1.CompareTo(value2) == 0,
            "!=" => value1.CompareTo(value2) != 0,
            ">" => value1.CompareTo(value2) > 0,
            ">=" => value1.CompareTo(value2) >= 0,
            "<" => value1.CompareTo(value2) < 0,
            "<=" => value1.CompareTo(value2) <= 0,
            _ => false,
        };
    }

    /// <summary>
    /// Compares the specified operation.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <param name="value1">The value1.</param>
    /// <param name="value2">The value2.</param>
    /// <returns><c>true</c> when the equality comparison of <paramref name="value1"/> and <paramref name="value2"/> by <paramref name="operation"/> holds; otherwise, <c>false</c>.</returns>
    public static bool Compare(string operation, object value1, object value2)
    {
        return operation switch
        {
            "==" => value1 == value2,
            "!=" => value1 != value2,
            _ => false,
        };
    }
}
