using ISynergy.Framework.Core.Attributes;
using System.Collections;
using System.Data;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

#pragma warning disable S3776 // cognitive complexity is inherent in DataTable projection with type inspection

namespace ISynergy.Framework.Core.Extensions.Base;

/// <summary>
/// Base collection extension
/// </summary>
internal static class BaseCollectionExtensions
{
    /// <summary>
    /// Shared contract text. A DataTable column is created with the property's own type, and
    /// <c>DataColumnCollection.Add</c> requires that type's public members to be preserved. Property types cannot be
    /// annotated at the source, so the requirement is surfaced to callers instead of being suppressed.
    /// </summary>
    internal const string DataTableColumnContract =
        "Column types come from the public properties of the item type. DataColumnCollection.Add requires their public members to be preserved; not trim-compatible.";

    /// <summary>
    /// Gets the DataTable column type of a property.
    /// </summary>
    /// <param name="property">The property.</param>
    /// <returns>The underlying type of the property.</returns>
    // The column type comes from a property on a type whose members the caller already had to preserve
    // (see the DynamicallyAccessedMembers annotation on T and on the Type overload), so DataColumnCollection.Add
    // can rely on it even though PropertyInfo.PropertyType itself carries no annotation.
    private static Type ColumnTypeOf(PropertyInfo property)
        => Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;

    /// <summary>
    /// Converts to datatable.
    /// </summary>
    /// <typeparam name="T">The type of the items.</typeparam>
    /// <param name="collection">The collection.</param>
    /// <param name="name">The name.</param>
    /// <returns>DataTable.</returns>
    [RequiresUnreferencedCode(DataTableColumnContract)]
    public static DataTable ToDataTableBase<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields)] T>(this IEnumerable<T> collection, string name) =>
        collection.ToDataTableBase(name, typeof(T));

    /// <summary>
    /// Converts to datatable.
    /// </summary>
    /// <param name="collection">The collection.</param>
    /// <param name="name">The name.</param>
    /// <param name="type">The type.</param>
    /// <returns>DataTable.</returns>
    [RequiresUnreferencedCode(DataTableColumnContract)]
    public static DataTable ToDataTableBase(this IEnumerable collection, string name, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields)] Type type) // NOSONAR
    {
        var dataTable = new DataTable()
        {
            TableName = name
        };

        //Populate the table
        if (collection is not null)
        {
            // Exclude all properties that are have the JsonIgnoreAttribute or are an Enumarable.
            var typeProperties = type.GetProperties()
                .Where(q => !q.IsDefined(typeof(DataTableIgnoreAttribute)) &&
                    (q.PropertyType == typeof(string) || !typeof(IEnumerable).IsAssignableFrom(q.PropertyType)))
                .ToArray();

            foreach (var typeProperty in typeProperties.EnsureNotNull())
            {
                dataTable.Columns.Add(typeProperty.Name, ColumnTypeOf(typeProperty)).AllowDBNull = true;
            }

            foreach (var item in collection.EnsureNotNull())
            {
                var dataRow = dataTable.NewRow();
                dataRow.BeginEdit();

                foreach (var typeProperty in typeProperties.EnsureNotNull())
                {
                    var temp = typeProperty.GetValue(item) ?? DBNull.Value;

                    if (temp is null || (temp.GetType().Name == "Char" && ((char)temp).Equals('\0')))
                    {
                        dataRow[typeProperty.Name] = DBNull.Value;
                    }
                    else
                    {
                        dataRow[typeProperty.Name] = temp;
                    }
                }

                dataRow.EndEdit();
                dataTable.Rows.Add(dataRow);
            }
        }

        return dataTable;
    }
}
