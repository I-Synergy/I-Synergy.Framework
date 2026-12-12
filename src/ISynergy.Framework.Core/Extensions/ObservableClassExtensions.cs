using ISynergy.Framework.Core.Abstractions.Base;
using System.Reflection;

namespace ISynergy.Framework.Core.Extensions;

/// <summary>
/// Extension methods for <see cref="IObservableClass"/>.
/// </summary>
public static class ObservableClassExtensions
{
    /// <summary>
    /// Gets the writable public properties of an observable instance, without the framework bookkeeping properties.
    /// </summary>
    /// <param name="observableClass">The observable instance.</param>
    /// <param name="includeMemo">When <c>true</c>, includes the <c>Memo</c> property.</param>
    /// <param name="includeAudit">When <c>true</c>, includes the audit properties (created/changed date and by).</param>
    /// <param name="includeReadOnly">When <c>true</c>, includes read-only properties.</param>
    /// <returns>The matching properties of the runtime type.</returns>
    public static IEnumerable<PropertyInfo> GetProperties(this IObservableClass observableClass, bool includeMemo = false, bool includeAudit = false, bool includeReadOnly = false)
    {
        return observableClass.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(q =>

            (includeReadOnly || q.CanWrite) &&
            !q.Name.Equals(nameof(IObservableClass.IsDisposed)) &&
            !q.Name.Equals(nameof(IObservableClass.IsDirty)) &&
            !q.Name.Equals(nameof(IObservableClass.Properties)) &&
            !q.Name.Equals(nameof(IObservableValidatedClass.AutomaticValidationTrigger)) &&
            !q.Name.Equals(nameof(IObservableValidatedClass.Error)) &&
            !q.Name.Equals(nameof(IObservableValidatedClass.Errors)) &&
            !q.Name.Equals(nameof(IObservableValidatedClass.HasErrors)) &&
            !q.Name.Equals(nameof(IObservableValidatedClass.IsValid)) &&
            !q.Name.Equals(nameof(IObservableValidatedClass.Validator)) &&
            !q.Name.Equals(nameof(IModel.Version)) &&
            !q.Name.Equals("Item") &&
            !q.Name.Equals("Items") &&
            (includeMemo || !q.Name.Equals(nameof(IModel.Memo))) &&
            (includeAudit || !q.Name.Equals(nameof(IModel.CreatedDate))) &&
            (includeAudit || !q.Name.Equals(nameof(IModel.CreatedBy))) &&
            (includeAudit || !q.Name.Equals(nameof(IModel.ChangedDate))) &&
            (includeAudit || !q.Name.Equals(nameof(IModel.ChangedBy))));
    }

    /// <summary>
    /// Compares the values of the writable public properties of two observable instances.
    /// </summary>
    /// <remarks>
    /// This is the explicit value comparison that <c>Equals</c> does not perform. Every property of
    /// <paramref name="observableClass"/> (memo and audit included) must exist on <paramref name="other"/> with an equal
    /// value. Values are compared with <see cref="object.Equals(object, object)"/>, so a nested observable value is
    /// compared by its own <c>Equals</c> (identity or reference), not by its values.
    /// </remarks>
    /// <param name="observableClass">The instance to compare.</param>
    /// <param name="other">The instance to compare with.</param>
    /// <returns><c>true</c> when all compared values are equal; otherwise, <c>false</c>.</returns>
    public static bool HasEqualValues(this IObservableClass observableClass, IObservableClass? other)
    {
        if (ReferenceEquals(observableClass, other))
            return true;

        if (other is null)
            return false;

        var otherProperties = other.GetProperties(includeMemo: true, includeAudit: true).ToList();

        foreach (var property in observableClass.GetProperties(includeMemo: true, includeAudit: true))
        {
            var otherProperty = otherProperties.FirstOrDefault(q => q.Name.Equals(property.Name));

            if (otherProperty is null)
                return false;

            if (!Equals(property.GetValue(observableClass), otherProperty.GetValue(other)))
                return false;
        }

        return true;
    }
}
