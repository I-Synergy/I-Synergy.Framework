using ISynergy.Framework.Core.Abstractions.Events;

namespace ISynergy.Framework.Core.Events;

/// <summary>
/// Class WeakAction.
/// Implements the <see cref="WeakAction" />
/// Implements the <see cref="IExecuteWithObject" />
/// </summary>
/// <typeparam name="T"></typeparam>
/// <seealso cref="WeakAction" />
/// <seealso cref="IExecuteWithObject" />
public class WeakAction<T> : WeakAction, IExecuteWithObject
{
    /// <summary>
    /// The static action
    /// </summary>
    private Action<T>? _staticAction;

    /// <summary>
    /// Gets the name of the method.
    /// </summary>
    /// <value>The name of the method.</value>
    public override string MethodName
    {
        get
        {
            if (_staticAction is not null)
            {
                return _staticAction.Method.Name;
            }

            return Method?.Name ?? string.Empty;
        }
    }

    /// <summary>
    /// Gets a value indicating whether this instance is alive.
    /// </summary>
    /// <value><c>true</c> if this instance is alive; otherwise, <c>false</c>.</value>
    public override bool IsAlive
    {
        get
        {
            var reference = Reference;

            // A static action has no target to collect; a non static action is alive while its target is.
            if (_staticAction is not null)
                return reference is null || reference.IsAlive;

            return reference is not null && reference.IsAlive;
        }
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="WeakAction{T}"/> class.
    /// </summary>
    /// <param name="action">The action.</param>
    /// <param name="keepTargetAlive">if set to <c>true</c> [keep target alive].</param>
    public WeakAction(Action<T> action, bool keepTargetAlive = false)
        : this(action.Target, action, keepTargetAlive)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="WeakAction{T}"/> class.
    /// </summary>
    /// <param name="target">The target.</param>
    /// <param name="action">The action.</param>
    /// <param name="keepTargetAlive">if set to <c>true</c> [keep target alive].</param>
    public WeakAction(object? target, Action<T>? action, bool keepTargetAlive = false)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (action.Method.IsStatic)
        {
            _staticAction = action;

            if (target is not null)
            {
                // Keep a reference to the target to control the
                // WeakAction's lifetime.
                Reference = new WeakReference(target);
            }

            return;
        }

        Method = action.Method;
        ActionReference = new WeakReference(action.Target);
        LiveReference = keepTargetAlive ? action.Target : null;
        Reference = new WeakReference(target);
    }

    /// <summary>
    /// Executes this instance.
    /// </summary>
    public new void Execute()
    {
        Execute(default!);
    }

    /// <summary>
    /// Executes the specified parameter.
    /// </summary>
    /// <param name="parameter">The parameter.</param>
    public void Execute(T parameter)
    {
        if (_staticAction is not null)
        {
            _staticAction(parameter);
            return;
        }

        var actionTarget = ActionTarget;

        if (IsAlive
            && Method is not null
            && HasReferenceTarget
            && actionTarget is not null)
        {
            Method.Invoke(
                actionTarget,
                [
                    parameter
                ]);
        }
    }

    /// <summary>
    /// Executes an action.
    /// </summary>
    /// <param name="parameter">A parameter passed as an object,
    /// to be casted to the appropriate type.</param>
    public void ExecuteWithObject(object parameter)
    {
        if (parameter is T typedParameter)
        {
            Execute(typedParameter);
        }
        else if (typeof(T).IsValueType && parameter != null)
        {
            // For value types, try to convert parameter to the expected type
            try
            {
                var convertedParameter = (T)Convert.ChangeType(parameter, typeof(T));
                Execute(convertedParameter);
            }
            catch
            {
                // If conversion fails, use default value
                Execute(default!);
            }
        }
        else
        {
            Execute(default!);
        }
    }

    /// <summary>
    /// Gets a value indicating whether a live or weak action reference is held.
    /// </summary>
    private bool HasReferenceTarget => LiveReference is not null || ActionReference is not null;

    /// <summary>
    /// Marks for deletion.
    /// </summary>
    public new void MarkForDeletion()
    {
        _staticAction = null;
        base.MarkForDeletion();
    }
}
