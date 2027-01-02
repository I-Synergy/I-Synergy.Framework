using ISynergy.Framework.Notifications.Client.Models;
using System.Text.Json.Serialization;

namespace ISynergy.Framework.Notifications.Client.Serialization;

/// <summary>
/// The JSON of what the device remembers, without reflection.
/// </summary>
[JsonSerializable(typeof(Dictionary<Guid, NotificationDeviceState>))]
[JsonSerializable(typeof(NotificationRegistrationState))]
internal sealed partial class NotificationStateJsonContext : JsonSerializerContext;
