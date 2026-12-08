using ISynergy.Framework.Core.Exceptions;
using ISynergy.Framework.Core.Extensions.Base;
using ISynergy.Framework.Core.Utilities;
using System.Collections;
using System.Data;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.Core.Extensions;

/// <summary>
/// Class EnumerableExtensions.
/// </summary>
public static class EnumerableExtensions
{
    /// <summary>
    /// Determines whether the two specified values have any flags in common.
    /// </summary>
    /// <param name="value">Value to test</param>
    /// <param name="desiredFlags">Flags we wish to find</param>
    /// <returns>Whether the two specified values have any flags in common.</returns>
    public static bool HasAny(this Enum value, Enum desiredFlags)
    {
        return desiredFlags.GetIndividualFlags().EnsureNotNull().Any(flag => value.HasFlag(flag));
    }

    /// <summary>
    /// Counts the pages of an <see cref="IEnumerable{T}" /> count result, according to a certain pagesize.
    /// </summary>
    /// <typeparam name="TSource">The type of the t source.</typeparam>
    /// <param name="source">The source.</param>
    /// <param name="pageSize">Has to be greater than 0.</param>
    /// <returns>System.Int32.</returns>
    /// <exception cref="ArgumentOutOfRangeException">pageSize - Value must be greater than 0.</exception>
    public static int CountPages<TSource>(this IEnumerable<TSource> source, int pageSize)
    {
        if (pageSize < 1)
            throw new ArgumentOutOfRangeException(nameof(pageSize), "Value must be greater than 0.");

        var countPages = Convert.ToDecimal(source.Count());
        return Convert.ToInt32(Math.Ceiling(countPages / pageSize));
    }

    /// <summary>
    /// Applies paging to a <see cref="IEnumerable{T}" />. Take note that this should be applied after
    /// any Where-clauses, to make sure you're not missing any results.
    /// </summary>
    /// <typeparam name="TSource">The type of the t source.</typeparam>
    /// <param name="source">The source.</param>
    /// <param name="pageIndex">Has to be non-negative.</param>
    /// <param name="pageSize">Has to be greater than 0.</param>
    /// <returns>IEnumerable&lt;TSource&gt;.</returns>
    /// <exception cref="ArgumentBelowZeroException">pageIndex</exception>
    /// <exception cref="ArgumentOutOfRangeException">pageSize - Value must be greater than 0.</exception>
    public static IEnumerable<TSource> ToPage<TSource>(this IEnumerable<TSource> source, int pageIndex, int pageSize = int.MaxValue)
    {
        if (pageIndex < 0)
            throw new ArgumentBelowZeroException(nameof(pageIndex));
        if (pageSize < 1)
            throw new ArgumentOutOfRangeException(nameof(pageSize), "Value must be greater than 0.");

        return ToPageSlice(source, pageIndex, pageSize);
    }

    /// <summary>
    /// Skips to the page and takes its items. The offset is computed in 64 bits: an int product overflows
    /// for large page sizes, and a negative Skip count returned the first page instead of an empty one.
    /// </summary>
    private static IEnumerable<TSource> ToPageSlice<TSource>(IEnumerable<TSource> source, int pageIndex, int pageSize)
    {
        var offset = (long)pageIndex * pageSize;
        if (offset > int.MaxValue)
            return Enumerable.Empty<TSource>();

        return source
            .Skip((int)offset)
            .Take(pageSize);
    }

    /// <summary>
    /// Orders the sequence by the specified key and then applies paging, guaranteeing a stable
    /// result order. Take note that this should be applied after any Where-clauses, to make sure
    /// you're not missing any results.
    /// </summary>
    /// <typeparam name="TSource">The type of the t source.</typeparam>
    /// <typeparam name="TKey">The type of the ordering key.</typeparam>
    /// <param name="source">The source.</param>
    /// <param name="orderBy">The ordering key selector, applied before <c>Skip</c>/<c>Take</c>.</param>
    /// <param name="pageIndex">Has to be non-negative.</param>
    /// <param name="pageSize">Has to be greater than 0.</param>
    /// <returns>IEnumerable&lt;TSource&gt;.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> or <paramref name="orderBy"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentBelowZeroException">pageIndex</exception>
    /// <exception cref="ArgumentOutOfRangeException">pageSize - Value must be greater than 0.</exception>
    public static IEnumerable<TSource> ToPage<TSource, TKey>(this IEnumerable<TSource> source, Func<TSource, TKey> orderBy, int pageIndex, int pageSize = int.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(orderBy);
        if (pageIndex < 0)
            throw new ArgumentBelowZeroException(nameof(pageIndex));
        if (pageSize < 1)
            throw new ArgumentOutOfRangeException(nameof(pageSize), "Value must be greater than 0.");

        return ToPageSlice(source.OrderBy(orderBy), pageIndex, pageSize);
    }

    /// <summary>
    /// Gets the flags.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>IEnumerable&lt;Enum&gt;.</returns>
    public static IEnumerable<Enum> GetFlags(this Enum value)
    {
        return GetFlags(value, ValuesOf(value.GetType()));
    }

    // Enum.GetValues(Type) creates an array of the enum type at run time, which NativeAOT cannot do for a
    // type it has not generated. EnumUtility.GetValues reads the underlying values instead.
    private static Enum[] ValuesOf(Type type) => EnumUtility.GetValues(type).ToArray();

    /// <summary>
    /// Gets the individual flags.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>IEnumerable&lt;Enum&gt;.</returns>
    public static IEnumerable<Enum> GetIndividualFlags(this Enum value)
    {
        return GetFlags(value, GetFlagValues(value.GetType()).ToArray());
    }

    /// <summary>
    /// Gets the flags.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="values">The values.</param>
    /// <returns>IEnumerable&lt;Enum&gt;.</returns>
    private static IEnumerable<Enum> GetFlags(Enum value, Enum[] values)
    {
        var bits = Convert.ToUInt64(value);
        var results = new List<Enum>();
        for (var i = values.Length - 1; i >= 0; i--)
        {
            var mask = Convert.ToUInt64(values[i]);
            if (i == 0 && mask == 0L)
                break;
            if ((bits & mask) == mask)
            {
                results.Add(values[i]);
                bits -= mask;
            }
        }
        if (bits != 0L)
            return Enumerable.Empty<Enum>();
        if (Convert.ToUInt64(value) != 0L)
            return results.Reverse<Enum>();
        if (bits == Convert.ToUInt64(value) && values.Length > 0 && Convert.ToUInt64(values[0]) == 0L)
            return values.Take(1);
        return Enumerable.Empty<Enum>();
    }

    /// <summary>
    /// Gets the flag values.
    /// </summary>
    /// <param name="enumType">Type of the enum.</param>
    /// <returns>IEnumerable&lt;Enum&gt;.</returns>
    private static IEnumerable<Enum> GetFlagValues(Type enumType)
    {
        ulong flag = 0x1;
        foreach (var value in ValuesOf(enumType).EnsureNotNull())
        {
            var bits = Convert.ToUInt64(value);
            if (bits == 0L)
                continue; // skip the zero value
            while (flag < bits) flag <<= 1;
            if (flag == bits)
                yield return value;
        }
    }

    /// <summary>
    /// Gets the type of t.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="_">The .</param>
    /// <returns>Type.</returns>
    public static Type GetTypeOfT<T>(this IEnumerable<T> _)
    {
        return typeof(T);
    }

    /// <summary>
    /// Converts to datatable.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="collection">The collection.</param>
    /// <param name="tableName">Name of the table.</param>
    /// <returns>DataTable.</returns>
    [RequiresUnreferencedCode("Column types come from the public properties of the item type; DataColumnCollection.Add requires their public members to be preserved. Not trim-compatible.")]
    public static DataTable ToDataTable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields)] T>(this IEnumerable<T> collection, string tableName) =>
        collection.ToDataTableBase(tableName);

    /// <summary>
    /// Converts to datatable.
    /// </summary>
    /// <param name="collection">The collection.</param>
    /// <param name="type">The type.</param>
    /// <param name="tableName">Name of the table.</param>
    /// <returns>DataTable.</returns>
    [RequiresUnreferencedCode("Column types come from the public properties of the item type; DataColumnCollection.Add requires their public members to be preserved. Not trim-compatible.")]
    public static DataTable ToDataTable(this IEnumerable collection, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields)] Type type, string tableName) =>
        collection.ToDataTableBase(tableName, type);
}
