using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Validation;
using System;
using System.Text.Json.Serialization;

namespace ISynergy.Framework.Core.Base;

/// <summary>
/// Class Property.
/// Implements the <see cref="IProperty{T}" />
/// </summary>
/// <typeparam name="T"></typeparam>
/// <seealso cref="IProperty{T}" />
// S3881: no finalizer on this type, so GC.SuppressFinalize() is omitted (Sonar S3971 forbids it).
#pragma warning disable S3881 // finalizer-free: GC.SuppressFinalize is omitted per S3971
public class Property<T> : IProperty<T>, IDisposable
{
    /// <summary>
    /// Occurs when [value changed].
    /// </summary>
    public event EventHandler? ValueChanged;
    /// <summary>
    /// The is original set
    /// </summary>
    private bool _isOriginalSet = false;
    /// <summary>
    /// The is dirty
    /// </summary>
    private bool _isDirty = true;
    /// <summary>
    /// The value
    /// </summary>
    private T _value = default!;
    /// <summary>
    /// The original value
    /// </summary>
    private T _originalValue = default!;

    /// <summary>
    /// Initializes a new instance of the <see cref="Property{T}"/> class.
    /// </summary>
    public Property(string name)
    {
        Argument.IsNotNullOrEmpty(name);

        Name = name;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Property{T}"/> class.
    /// </summary>
    /// <param name="name"></param>
    /// <param name="value">The value.</param>
    public Property(string name, T value)
        : this(name)
    {
        Value = value;
    }

    /// <summary>
    /// Gets a value indicating whether this instance is dirty.
    /// </summary>
    /// <value><c>true</c> if this instance is dirty; otherwise, <c>false</c>.</value>
    [JsonIgnore]
    public bool IsDirty
    {
        get { return _isDirty; }
        private set { Set(ref _isDirty, value); }
    }

    /// <summary>
    /// Name of the property.
    /// </summary>
    [JsonIgnore]
    public string Name { get; private set; }

    /// <summary>
    /// Gets or sets the value.
    /// </summary>
    /// <value>The value.</value>
    public T Value
    {
        get { return _value; }
        set
        {
            if (!IsOriginalSet)
                OriginalValue = value;

            Set(ref _value, value);
            IsDirty = true;
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Gets a value indicating whether this instance is original set.
    /// </summary>
    /// <value><c>true</c> if this instance is original set; otherwise, <c>false</c>.</value>
    [JsonIgnore]
    public bool IsOriginalSet
    {
        get { return _isOriginalSet; }
        private set { Set(ref _isOriginalSet, value); }
    }

    /// <summary>
    /// Gets or sets the original value.
    /// </summary>
    /// <value>The original value.</value>
    [JsonIgnore]
    public T OriginalValue
    {
        get { return _originalValue; }
        set
        {
            IsOriginalSet = true;
            Set(ref _originalValue, value);
        }
    }

    /// <summary>
    /// Sets the specified storage.
    /// </summary>
    /// <typeparam name="TT"></typeparam>
    /// <param name="storage">The storage.</param>
    /// <param name="value">The value.</param>
    private static void Set<TT>(ref TT storage, TT value)
    {
        if (!ObservableIdentity.AreSame(storage, value))
            storage = value;
    }

    /// <summary>
    /// Resets the changes.
    /// </summary>
    public void ResetChanges()
    {
        Value = OriginalValue;
        IsDirty = false;
    }

    /// <summary>
    /// Marks as clean.
    /// </summary>
    public void MarkAsClean()
    {
        OriginalValue = Value;
        IsDirty = false;
    }

    /// <summary>
    /// Returns a <see cref="string" /> that represents this instance.
    /// </summary>
    /// <returns>A <see cref="string" /> that represents this instance.</returns>
    public override string ToString() => Value?.ToString() ?? string.Empty;

    /// <summary>
    /// Releases all resources used by the <see cref="Property{T}"/> and clears the ValueChanged event subscribers.
    /// </summary>
    public void Dispose()
    {
        Dispose(true);
    }

    /// <summary>
    /// Releases the managed resources used by this property.
    /// </summary>
    /// <param name="disposing"><c>true</c> to release managed resources.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
            ValueChanged = null;
    }
}
#pragma warning restore S3881
