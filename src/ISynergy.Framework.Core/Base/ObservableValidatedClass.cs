using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Attributes;
using ISynergy.Framework.Core.Extensions;
using System.Collections;
using System.Collections.ObjectModel;

#pragma warning disable S3267 // foreach loops used to unsubscribe delegates; cannot be LINQ due to collection mutation
#pragma warning disable S3172 // delegate subtraction is intentional for event handler cleanup
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using System.Xml.Serialization;

namespace ISynergy.Framework.Core.Base;

/// <summary>
/// Class ObservableClass.
/// Implements the <see cref="IObservableValidatedClass" />
/// </summary>
/// <seealso cref="IObservableValidatedClass" />
public abstract class ObservableValidatedClass : ObservableClass, IObservableValidatedClass
{
    protected EventHandler<DataErrorsChangedEventArgs>? _errorsChanged;

    /// <summary>
    /// Automatic validation trigger.
    /// </summary>
    [JsonIgnore]
    [DataTableIgnore]
    [XmlIgnore]
    [Display(AutoGenerateField = false)]
    public bool AutomaticValidationTrigger
    {
        get => GetValue<bool>();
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
    /// Checks if both objects are the same based on common identity property.
    /// </summary>
    /// <param name="obj">The object to compare with the current object.</param>
    /// <returns><c>true</c> if the specified <see cref="object" /> is equal to this instance; otherwise, <c>false</c>.</returns>
    public override bool Equals(object? obj) // NOSONAR
    {
        if (ReferenceEquals(this, obj))
            return true;

        if (obj is IObservableValidatedClass observable && observable.HasIdentityProperty())
            return observable.GetIdentityValue()!.Equals(this.GetIdentityValue());

        return base.Equals(obj);
    }

    public override int GetHashCode()
    {
        var identityValue = this.GetIdentityValue();

        if (identityValue is not null)
            return identityValue.GetHashCode();

        return base.GetHashCode();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ObservableValidatedClass" /> class.
    /// </summary>
    /// <param name="automaticValidationTrigger">The validation.</param>
    protected ObservableValidatedClass(bool automaticValidationTrigger = false)
    {
        AutomaticValidationTrigger = automaticValidationTrigger;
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
    // The reflection runs over this instance's own properties. A type the application instantiates is
    // preserved by the trimmer together with its properties, so validation stays safe without pushing a
    // RequiresUnreferencedCode contract onto every caller.
    [UnconditionalSuppressMessage("Trimming", "IL2075:UnrecognizedReflectionPattern",
        Justification = "GetProperties runs over this instance's own type, which the application instantiates and the trimmer preserves.")]
    public bool Validate(bool validateUnderlayingProperties = true)
    {
        ClearErrors();

        if (validateUnderlayingProperties)
        {
            foreach (var property in this.GetType().GetProperties().Where(q => q.PropertyType.GetInterfaces().Contains(typeof(IObservableValidatedClass)) && !q.IsDefined(typeof(IgnoreValidationAttribute))).EnsureNotNull())
            {
                if (property.GetValue(this, null) is ObservableValidatedClass observable &&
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

    /// <summary>
    /// Reverts this instance.
    /// </summary>
    public override void Revert()
    {
        base.Revert();

        if (AutomaticValidationTrigger)
            ValidateNested();
    }

    /// <summary>
    /// Marks as clean.
    /// </summary>
    public override void MarkAsClean()
    {
        base.MarkAsClean();

        if (AutomaticValidationTrigger)
            ValidateNested();
    }

    // The reflection in Validate is intrinsic to this class, so the internal call sites do not need to
    // carry the RequiresUnreferencedCode contract outward to Revert and MarkAsClean.
    [UnconditionalSuppressMessage("Trimming", "IL2026:RequiresUnreferencedCode",
        Justification = "Validate reflects over this instance's own properties, which are preserved because the type is instantiated by the application.")]
    private void ValidateNested() => Validate();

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

        return Errors is not null ? Errors.SelectMany(m => m.Value.ToList()).ToList() : Enumerable.Empty<string>();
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
    /// <summary>
    /// Releases unmanaged and - optionally - managed resources.
    /// </summary>
    /// <param name="disposing"><c>true</c> to release both managed and unmanaged resources; <c>false</c> to release only unmanaged resources.</param>
    protected override void Dispose(bool disposing)
    {
        if (_disposed)
            return;

        base.Dispose(disposing);

        if (disposing)
        {
            // free managed resources
            Validator = null;

            Errors = null;

            if (_errorsChanged is not null)
            {
                foreach (var @delegate in _errorsChanged.GetInvocationList())
                {
                    if (@delegate is not null)
                        _errorsChanged -= (EventHandler<DataErrorsChangedEventArgs>)@delegate;
                }
            }
        }
    }

    protected override async ValueTask DisposeAsyncCore()
    {
        if (_disposed)
            return;

        _errorsChanged = null;

        await base.DisposeAsyncCore().ConfigureAwait(false);

        //Async dispose of managed resources
        Validator = null;

        Errors?.Clear();
    }
    #endregion
}
