using System.Reflection;

namespace ISynergy.Framework.Core.Events;

/// <summary>
/// Class WeakAction.
/// </summary>
public class WeakAction
{
    /// <summary>
    /// The static action
    /// </summary>
    private Action? _staticAction;

    /// <summary>
    /// Gets or sets the method.
    /// </summary>
    /// <value>The method.</value>
    protected MethodInfo? Method { get; set; }

    /// <summary>
    /// Gets the name of the method.
    /// </summary>
    /// <value>The name of the method.</value>
    public virtual string MethodName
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
    /// Gets or sets the action reference.
    /// </summary>
    /// <value>The action reference.</value>
    protected WeakReference? ActionReference { get; set; }

    /// <summary>
    /// Gets or sets the live reference.
    /// </summary>
    /// <value>The live reference.</value>
    protected object? LiveReference { get; set; }

    /// <summary>
    /// Gets or sets the reference.
    /// </summary>
    /// <value>The reference.</value>
    protected WeakReference? Reference { get; set; }

    /// <summary>
    /// Gets a value indicating whether this instance is static.
    /// </summary>
    /// <value><c>true</c> if this instance is static; otherwise, <c>false</c>.</value>
    public bool IsStatic
    {
        get
        {
            return _staticAction is not null;
        }
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="WeakAction"/> class.
    /// </summary>
    protected WeakAction()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="WeakAction"/> class.
    /// </summary>
    /// <param name="action">The action.</param>
    /// <param name="keepTargetAlive">if set to <c>true</c> [keep target alive].</param>
    public WeakAction(Action action, bool keepTargetAlive = false)
        : this(action.Target, action, keepTargetAlive)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="WeakAction"/> class.
    /// </summary>
    /// <param name="target">The target.</param>
    /// <param name="action">The action.</param>
    /// <param name="keepTargetAlive">if set to <c>true</c> [keep target alive].</param>
    public WeakAction(object? target, Action action, bool keepTargetAlive = false)
    {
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
    /// Gets a value indicating whether this instance is alive.
    /// </summary>
    /// <value><c>true</c> if this instance is alive; otherwise, <c>false</c>.</value>
    public virtual bool IsAlive
    {
        get
        {
            var reference = Reference;

            if (_staticAction is not null)
                return reference is null || reference.IsAlive;

            // Non static action: alive while it is kept alive explicitly or its target is still reachable.
            if (LiveReference is not null)
                return true;

            return reference is not null && reference.IsAlive;
        }
    }

    /// <summary>
    /// Gets the target.
    /// </summary>
    /// <value>The target.</value>
    public object? Target
    {
        get
        {
            if (Reference is null)
            {
                return null;
            }

            return Reference.Target;
        }
    }

    /// <summary>
    /// Gets the action target.
    /// </summary>
    /// <value>The action target.</value>
    protected object? ActionTarget
    {
        get
        {
            if (LiveReference is not null)
            {
                return LiveReference;
            }

            if (ActionReference is null)
            {
                return null;
            }

            return ActionReference.Target;
        }
    }

    /// <summary>
    /// Executes this instance.
    /// </summary>
    public void Execute()
    {
        if (_staticAction is not null)
        {
            _staticAction();
            return;
        }

        if (IsAlive && Method is not null && HasReferenceTarget && ActionTarget is not null)
        {
            Method.Invoke(ActionTarget, null);
            return;
        }
    }

    /// <summary>
    /// Gets a value indicating whether a live or weak action reference is held.
    /// </summary>
    private bool HasReferenceTarget => LiveReference is not null || ActionReference is not null;

    /// <summary>
    /// Marks for deletion.
    /// </summary>
    public void MarkForDeletion()
    {
        Reference = null;
        ActionReference = null;
        LiveReference = null;
        Method = null;
        _staticAction = null;
    }
}
