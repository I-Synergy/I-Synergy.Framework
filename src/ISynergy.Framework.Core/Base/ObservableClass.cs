using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Attributes;
using ISynergy.Framework.Core.Extensions;
using System.Collections.Concurrent;
using System.Collections;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using System.Xml.Serialization;

namespace ISynergy.Framework.Core.Base;

/// <summary>
/// Base class for observable objects: property change notification, dirty tracking, identity-based
/// equality and data validation (<see cref="IObservableValidatedClass"/>).
/// </summary>
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)]
public abstract class ObservableClass : IObservableClass, IObservableValidatedClass
{
    protected PropertyChangedEventHandler? _propertyChanged;
    protected EventHandler<DataErrorsChangedEventArgs>? _errorsChanged;
    protected bool _disposed;

    /// <summary>
    /// Gets or sets the IsDisposed property value.
    /// </summary>
    [JsonIgnore]
    [DataTableIgnore]
    [XmlIgnore]
    [Display(AutoGenerateField = false)]
    public bool IsDisposed
    {
        get => _disposed;
    }

    /// <summary>
    /// Gets the properties.
    /// </summary>
    /// <value>The properties.</value>
    [JsonIgnore]
    [DataTableIgnore]
    [XmlIgnore]
    [Display(AutoGenerateField = false)]
    public ConcurrentDictionary<string, IProperty> Properties { get; } = new ConcurrentDictionary<string, IProperty>();

    System.Collections.Generic.IDictionary<string, IProperty> IObservableClass.Properties => Properties;

    /// <summary>
    /// Gets a value indicating whether this instance is dirty.
    /// </summary>
    /// <value><c>true</c> if this instance is dirty; otherwise, <c>false</c>.</value>
    [JsonIgnore]
    [DataTableIgnore]
    [XmlIgnore]
    [Display(AutoGenerateField = false)]
    public bool IsDirty
    {
        get { return Properties.Any(x => x.Value.IsDirty); }
    }

    /// <summary>
    /// Determines whether the specified object represents the same instance.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    /// <item>The same reference is equal.</item>
    /// <item>An object of a different runtime type is not equal.</item>
    /// <item>When the type has an <see cref="IdentityAttribute"/> property with a saved (non-default) value, two objects are equal when their identity values are equal.</item>
    /// <item>Otherwise (no identity, or a transient identity) only the same reference is equal.</item>
    /// </list>
    /// Property values are not compared; use <see cref="ObservableClassExtensions.HasEqualValues(IObservableClass, IObservableClass?)"/> for that.
    /// </remarks>
    /// <param name="obj">The object to compare with the current object.</param>
    /// <returns><c>true</c> if the specified <see cref="object" /> is equal to this instance; otherwise, <c>false</c>.</returns>
    public override bool Equals(object? obj)
    {
        if (ReferenceEquals(this, obj))
            return true;

        if (obj is null || obj.GetType() != GetType())
            return false;

        var identity = ObservableIdentity.FindIdentityProperty(this);

        if (identity is null)
            return false;

        var value = identity.GetValue(this);
        var otherValue = identity.GetValue(obj);

        if (ObservableIdentity.IsTransient(value) || ObservableIdentity.IsTransient(otherValue))
            return false;

        return Equals(value, otherValue);
    }

    /// <summary>
    /// Returns a hash code consistent with <see cref="Equals(object?)"/>.
    /// </summary>
    /// <remarks>
    /// A saved identity hashes with the runtime type and the identity value. A transient instance hashes with its
    /// reference, matching reference equality.
    /// </remarks>
    /// <returns>A hash code for this instance, suitable for use in hashing algorithms and data structures like a hash table.</returns>
    public override int GetHashCode()
    {
        var value = ObservableIdentity.FindIdentityProperty(this)?.GetValue(this);

        if (ObservableIdentity.IsTransient(value))
            return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);

        return HashCode.Combine(GetType(), value);
    }

    /// <summary>
    /// Gets the value.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="propertyName">Name of the property.</param>
    /// <returns>T.</returns>
    protected T GetValue<T>([CallerMemberName] string? propertyName = "")
    {
        if (propertyName is not null && Properties.GetOrAdd(propertyName, key => new Property<T>(key)) is IProperty<T> property)
            return property.Value!;

        return default!;
    }

    [JsonIgnore]
    [DataTableIgnore]
    [XmlIgnore]
    [Display(AutoGenerateField = false)]
    protected bool IsInCleanup { get; set; }

    /// <summary>
    /// Sets the value.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="value">The value.</param>
    /// <param name="propertyName">Name of the property.</param>
    protected void SetValue<T>(T value, [CallerMemberName] string? propertyName = "")
    {
        SetValueCore<T>(value, propertyName, !IsInCleanup);
    }

    /// <summary>
    /// Sets the value.
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="field">The field.</param>
    /// <param name="value">The value.</param>
    /// <param name="propertyName">Name of the property.</param>
    protected void SetValue<T>(ref T field, T value, [CallerMemberName] string? propertyName = "")
    {
        SetValueCore<T>(value, propertyName, !IsInCleanup);
        field = value;
    }

    private void SetValueCore<T>(T value, string? propertyName, bool shouldRaiseEvents)
    {
        if (propertyName is null)
            return;

        if (Properties.GetOrAdd(propertyName, key => new Property<T>(key)) is not IProperty<T> property) return;

        // During cleanup or when events are suppressed, just set the value
        if (!shouldRaiseEvents || IsInCleanup)
        {
            property.Value = value;
            return;
        }

        ThrowIfDisposed();

        var previous = property.Value;
        // Observable values are compared by reference here, not with Equals: a different instance that has the
        // same identity is still stored and reported as a change.
        bool shouldUpdate = !property.IsOriginalSet ||
                           !ObservableIdentity.AreSame(value, previous) ||
                           (typeof(T).IsNullableType() && value is null);

        if (shouldUpdate)
        {
            property.Value = value;
            RaisePropertyChanged(propertyName);
        }
    }

    /// <summary>
    /// Reverts this instance.
    /// </summary>
    public virtual void Revert()
    {
        foreach (var property in Properties.EnsureNotNull())
            property.Value.ResetChanges();

        if (AutomaticValidationTrigger)
            ValidateNested();
    }

    /// <summary>
    /// Marks as clean.
    /// </summary>
    public virtual void MarkAsClean()
    {
        foreach (var property in Properties.EnsureNotNull())
            property.Value.MarkAsClean();

        if (AutomaticValidationTrigger)
            ValidateNested();
    }

    #region INotifyPropertyChanged
    /// <summary>
    /// Occurs when a property value changes.
    /// </summary>
    /// <returns></returns>
    public event PropertyChangedEventHandler? PropertyChanged
    {
        add
        {
            ThrowIfDisposed();
            _propertyChanged += value;
        }
        remove
        {
            _propertyChanged -= value;
        }
    }

    /// <summary>
    /// Called when [property changed].
    /// </summary>
    /// <param name="propertyName">Name of the property.</param>
    public virtual void RaisePropertyChanged([CallerMemberName] string? propertyName = "")
    {
        ThrowIfDisposed();

        var handler = _propertyChanged;
        if (handler != null)
        {
            // Invoke each handler individually to prevent one exception from stopping others
            Exception? capturedException = null;
            var handlers = handler.GetInvocationList().OfType<PropertyChangedEventHandler>();
            foreach (var h in handlers)
            {
                try
                {
                    h.Invoke(this, new PropertyChangedEventArgs(propertyName));
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Exception in PropertyChanged handler for {GetType().Name}: {ex.Message}");
                    capturedException = ex;
                }
            }

            if (capturedException is not null)
                throw capturedException;
        }
    }
    #endregion

    /// <summary>
    /// Automatic validation trigger.
    /// </summary>
    [JsonIgnore]
    [DataTableIgnore]
    [XmlIgnore]
    [Display(AutoGenerateField = false)]
    public bool AutomaticValidationTrigger
    {
        // Read without creating an entry: GetValue would add a dirty Property to Properties.
        get => Properties.TryGetValue(nameof(AutomaticValidationTrigger), out var property) && (property as IProperty<bool>)?.Value == true;
        set => SetValue(value);
    }

    /// <summary>
    /// Gets or sets the validator.
    /// </summary>
    /// <value>The validator.</value>
    [JsonIgnore]
    [DataTableIgnore]
    [XmlIgnore]
    [Display(AutoGenerateField = false)]
    public Action<IObservableValidatedClass>? Validator { set; get; }

    /// <summary>
    /// Returns true if ... is valid.
    /// </summary>
    /// <value><c>true</c> if this instance is valid; otherwise, <c>false</c>.</value>
    [JsonIgnore]
    [DataTableIgnore]
    [XmlIgnore]
    [Display(AutoGenerateField = false)]
    public bool IsValid => !HasErrors;

    /// <summary>
    /// Initializes a new instance of the <see cref="ObservableClass" /> class.
    /// </summary>
    /// <param name="automaticValidationTrigger">The validation.</param>
    protected ObservableClass(bool automaticValidationTrigger = false)
    {
        // Stored only when enabled: a class that does not validate keeps no entry in Properties.
        if (automaticValidationTrigger)
            AutomaticValidationTrigger = true;

        ErrorsChanged += ObservableClass_ErrorsChanged;
    }

    private void ObservableClass_ErrorsChanged(object? sender, DataErrorsChangedEventArgs e)
    {
        RaisePropertyChanged(nameof(HasErrors));
        RaisePropertyChanged(nameof(Errors));
    }

    /// <summary>
    /// Clears all validation errors.
    /// </summary>
    /// <returns><c>true</c> if the instance is valid after clearing errors; otherwise, <c>false</c>.</returns>
    public bool ClearErrors()
    {
        Errors?.Clear();

        RaisePropertyChanged(nameof(IsValid));
        OnErrorsChanged(nameof(Errors));

        return IsValid;
    }

    /// <summary>
    /// Validates this instance and optionally validates underlying properties.
    /// </summary>
    /// <param name="validateUnderlayingProperties">if set to <c>true</c>, validates underlying properties that implement <see cref="IObservableValidatedClass"/>.</param>
    /// <returns><c>true</c> if validation passed; otherwise, <c>false</c>.</returns>
    public bool Validate(bool validateUnderlayingProperties = true)
    {
        ClearErrors();

        if (validateUnderlayingProperties)
        {
            foreach (var property in GetNestedValidatedProperties(this))
            {
                if (property.GetValue(this, null) is ObservableClass observable &&
                    !observable.Validate(validateUnderlayingProperties) &&
                    observable.Errors is not null &&
                    Errors is not null)
                {
                    Errors.AddRange(observable.Errors);
                    observable.Errors.Clear();
                }
            }
        }

        Validator?.Invoke(this);

        RaisePropertyChanged(nameof(IsValid));
        OnErrorsChanged(nameof(Errors));

        return IsValid;
    }

    private void ValidateNested() => Validate();

    /// <summary>
    /// Gets the public properties whose values are validated together with this instance.
    /// </summary>
    /// <param name="owner">The instance whose properties are enumerated.</param>
    /// <returns>Properties typed as <see cref="IObservableValidatedClass"/> and not marked <see cref="IgnoreValidationAttribute"/>.</returns>
    /// <remarks>
    /// The parameter is typed <see cref="IObservableClass"/>, which carries <c>DynamicallyAccessedMembers(PublicProperties)</c>,
    /// so the runtime type's public properties are preserved without a trim suppression.
    /// </remarks>
    private static IEnumerable<PropertyInfo> GetNestedValidatedProperties(IObservableClass owner) =>
        owner.GetType()
            .GetProperties()
            .Where(property => typeof(IObservableValidatedClass).IsAssignableFrom(property.PropertyType) &&
                               !property.IsDefined(typeof(IgnoreValidationAttribute)));

    #region IDataErrorInfo
    public void AddValidationError(string propertyName, string errorMessage)
    {
        Errors?.Add(new KeyValuePair<string, string>(propertyName, errorMessage));

        OnErrorsChanged(nameof(Errors));
        RaisePropertyChanged(nameof(IsValid));
    }


    [JsonIgnore]
    [DataTableIgnore]
    [XmlIgnore]
    [Display(AutoGenerateField = false)]
    public ObservableCollection<KeyValuePair<string, string>>? Errors { get; private set; } = [];

    [JsonIgnore]
    [DataTableIgnore]
    [XmlIgnore]
    [Display(AutoGenerateField = false)]
    public string Error
    {
        get
        {
            return string.Empty;
        }
    }

    [JsonIgnore]
    [DataTableIgnore]
    [XmlIgnore]
    [Display(AutoGenerateField = false)]
    public string this[string propertyName]
    {
        get
        {
            if (!string.IsNullOrEmpty(propertyName) && Errors is not null && Errors.Any(a => a.Key.Equals(propertyName)))
                return Errors
                    .FirstOrDefault(q => q.Key.Equals(propertyName))
                    .Value ?? propertyName;
            return string.Empty;
        }
    }
    #endregion

    #region INotifyDataErrorInfo Members

    public event EventHandler<DataErrorsChangedEventArgs>? ErrorsChanged
    {
        add
        {
            ThrowIfDisposed();
            _errorsChanged += value;
        }
        remove
        {
            _errorsChanged -= value;
        }
    }

    protected virtual void OnErrorsChanged([CallerMemberName] string? propertyName = "")
    {
        ThrowIfDisposed();
        _errorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(propertyName));
    }

    public IEnumerable GetErrors(string? propertyName)
    {
        if (!string.IsNullOrEmpty(propertyName))
        {
            if (Errors is not null && Errors.Any(a => a.Key.Equals(propertyName)))
            {
                return Errors
                    .Where(q => q.Key.Equals(propertyName))
                    .Select(s => s.Value)
                    .ToList();
            }

            return Enumerable.Empty<string>();
        }

        return Errors is not null ? Errors.Select(m => m.Value).ToList() : Enumerable.Empty<string>();
    }

    [JsonIgnore]
    [DataTableIgnore]
    [XmlIgnore]
    [Display(AutoGenerateField = false)]
    public bool HasErrors
    {
        get => Errors is not null && Errors.Any(a => a.Value.Length != 0);
    }

    public bool HasError(string property) => Errors is not null && Errors.Any(a => a.Key.Equals(property));
    #endregion

    #region IDisposable & IAsyncDisposable
    // Dispose() calls Dispose(true)
    /// <summary>
    /// Performs application-defined tasks associated with freeing, releasing, or resetting unmanaged resources.
    /// </summary>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    // The bulk of the clean-up code is implemented in Dispose(bool)
    /// <summary>
    /// Releases unmanaged and - optionally - managed resources.
    /// </summary>
    /// <param name="disposing"><c>true</c> to release both managed and unmanaged resources; <c>false</c> to release only unmanaged resources.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
            return;

        if (disposing)
        {
            // free managed resources
            if (Properties is not null)
            {
                //Dispose of all properties that implement IDisposable
                foreach (var property in Properties.Values)
                {
                    (property as IDisposable)?.Dispose();
                }

                Properties.Clear();
            }

            // Clear event handlers to prevent memory leaks
            // Since _propertyChanged is a field-backed event, we can simply set it to null
            _propertyChanged = null;

            // Release validation state
            Validator = null;
            Errors = null;
            _errorsChanged = null;
        }

        // free native resources if there are any.
        _disposed = true;
    }

    public async ValueTask DisposeAsync()
    {
        await DisposeAsyncCore().ConfigureAwait(false);

        Dispose(disposing: true);
    }

    protected virtual async ValueTask DisposeAsyncCore()
    {
        if (_disposed)
            return;

        _errorsChanged = null;

        //Async dispose of managed resources
        if (Properties is not null)
        {
            //Dispose of all properties that implement IAsyncDisposable
            foreach (var property in Properties.Values)
            {
                if (property is IAsyncDisposable asyncDisposable)
                    await asyncDisposable.DisposeAsync().ConfigureAwait(false);
            }

            Properties.Clear();
        }

        // Clear event handlers to prevent memory leaks
        // Since _propertyChanged is a field-backed event, we can simply set it to null
        _propertyChanged = null;

        Validator = null;
        Errors?.Clear();

        _disposed = true;
    }

    protected void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }
    #endregion
}
