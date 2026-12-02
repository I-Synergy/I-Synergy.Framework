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
    /// Converts to datatable.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="collection">The collection.</param>
    /// <param name="name">The name.</param>
    /// <returns>DataTable.</returns>
    // The column type comes from a property on a type whose members the caller already had to preserve
    // (see the DynamicallyAccessedMembers annotation on T and on the Type overload), so DataColumnCollection.Add
    // can rely on it even though PropertyInfo.PropertyType itself carries no annotation.
    private static Type ColumnTypeOf(PropertyInfo property)
        => Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;

    public static DataTable ToDataTableBase<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicFields)] T>(this IEnumerable<T> collection, string name) =>
        collection.ToDataTableBase(name, typeof(T));

    /// <summary>
    /// Converts to datatable.
    /// </summary>
    /// <param name="collection">The collection.</param>
    /// <param name="name">The name.</param>
    /// <param name="type">The type.</param>
    /// <returns>DataTable.</returns>
    [UnconditionalSuppressMessage("Trimming", "IL2072:UnrecognizedReflectionPattern",
        Justification = "The property types belong to a type whose members the caller declared as preserved via the DynamicallyAccessedMembers annotation on this parameter.")]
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
