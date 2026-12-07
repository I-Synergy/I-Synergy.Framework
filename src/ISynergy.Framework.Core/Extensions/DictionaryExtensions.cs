using System.Diagnostics.CodeAnalysis;


namespace ISynergy.Framework.Core.Extensions;

/// <summary>
/// Dictionary extensions.
/// </summary>
public static class DictionaryExtensions
{
    /// <summary>
    ///   Checks whether two dictionaries have the same contents.
    /// </summary>
    /// 
    public static bool IsEqual<TKey, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)] TValue>(this IDictionary<TKey, TValue>? a, IDictionary<TKey, TValue>? b)
        where TKey : notnull
    {
        if (ReferenceEquals(a, b))
            return true;

        if (a is null || b is null)
            return false;

        if (a.Count != b.Count)
            return false;

        var aKeys = new HashSet<TKey>(a.Keys);
        var bKeys = new HashSet<TKey>(b.Keys);
        if (!aKeys.SetEquals(bKeys))
            return false;

        return StringExtensions.HasMethod<TValue>("SetEquals")
            ? AreSetValuesEqual(a, b, aKeys)
            : AreValuesEqual(a, b, aKeys);
    }

    /// <summary>
    ///   Compares the values of the shared keys with the value type's own <c>SetEquals</c> method.
    ///   When that method does not exist, the values are considered equal.
    /// </summary>
    private static bool AreSetValuesEqual<TKey, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicMethods)] TValue>(IDictionary<TKey, TValue> a, IDictionary<TKey, TValue> b, HashSet<TKey> aKeys)
        where TKey : notnull
    {
        var setEquals = typeof(TValue).GetMethod("SetEquals");
        if (setEquals is null)
            return true;

        foreach (var k in aKeys.EnsureNotNull())
        {
            var aValue = a[k];
            var bValue = b[k];

            if (aValue is null)
            {
                if (bValue is not null)
                    return false;
                continue;
            }

            if (!(bool)(setEquals.Invoke(aValue, [bValue]) ?? false))
                return false;
        }

        return true;
    }

    /// <summary>
    ///   Compares the values of the shared keys with <see cref="object.Equals(object?)"/>.
    /// </summary>
    private static bool AreValuesEqual<TKey, TValue>(IDictionary<TKey, TValue> a, IDictionary<TKey, TValue> b, HashSet<TKey> aKeys)
        where TKey : notnull
    {
        foreach (var k in aKeys.EnsureNotNull())
        {
            var aValue = a[k];
            var bValue = b[k];

            if (aValue is null)
                return bValue is null;

            if (!aValue.Equals(bValue))
                return false;
        }

        return true;
    }
}
