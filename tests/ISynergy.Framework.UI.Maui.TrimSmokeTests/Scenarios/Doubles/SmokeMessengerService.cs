using ISynergy.Framework.Core.Abstractions.Services;

namespace ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;

/// <summary>
/// An <see cref="IMessengerService"/> that drops every registration and message. The settings scenarios do not sign in.
/// </summary>
public sealed class SmokeMessengerService : IMessengerService
{
    /// <inheritdoc />
    public void Register<TMessage>(object recipient, Action<TMessage> action, bool keepTargetAlive = false)
    {
    }

    /// <inheritdoc />
    public void Register<TMessage>(object recipient, object token, Action<TMessage> action, bool keepTargetAlive = false)
    {
    }

    /// <inheritdoc />
    public void Register<TMessage>(object recipient, object token, bool receiveDerivedMessagesToo, Action<TMessage> action, bool keepTargetAlive = false)
    {
    }

    /// <inheritdoc />
    public void Register<TMessage>(object recipient, bool receiveDerivedMessagesToo, Action<TMessage> action, bool keepTargetAlive = false)
    {
    }

    /// <inheritdoc />
    public void Send<TMessage>(TMessage message)
    {
    }

    /// <inheritdoc />
    public void Send<TMessage, TTarget>(TMessage message)
    {
    }

    /// <inheritdoc />
    public void Send<TMessage>(TMessage message, object token)
    {
    }

    /// <inheritdoc />
    public void Unregister(object recipient)
    {
    }

    /// <inheritdoc />
    public void Unregister<TMessage>(object recipient)
    {
    }

    /// <inheritdoc />
    public void Unregister<TMessage>(object recipient, object token)
    {
    }

    /// <inheritdoc />
    public void Unregister<TMessage>(object recipient, Action<TMessage> action)
    {
    }

    /// <inheritdoc />
    public void Unregister<TMessage>(object recipient, object token, Action<TMessage> action)
    {
    }
}
