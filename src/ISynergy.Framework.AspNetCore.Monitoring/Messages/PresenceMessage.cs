using ISynergy.Framework.MessageBus.Models;

namespace ISynergy.Framework.AspNetCore.Monitoring.Messages;

/// <summary>
/// Tells that a user connected or disconnected. It carries the event under two names: <c>event</c>, and
/// <c>message</c>, the name that the <c>HubMessage</c> of the monitoring client reads.
/// </summary>
/// <param name="channel">The group the message is sent to.</param>
/// <param name="event">The name of the event.</param>
/// <param name="username">The name of the user.</param>
internal sealed class PresenceMessage(string channel, string @event, string username)
    : HubMessage<string>(channel, @event, username)
{
    /// <summary>Gets the name of the event.</summary>
    public string Message => Event;
}
