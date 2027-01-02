using ISynergy.Framework.Notifications.Messages;
using ISynergy.Framework.Notifications.Models;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ISynergy.Framework.Notifications.Serialization;

/// <summary>
/// The JSON of the notification server, without reflection. Enumerations are numbers, so that a client reads a value
/// that was added after it was built.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(NotificationList))]
[JsonSerializable(typeof(PersonalNotificationList))]
[JsonSerializable(typeof(NotificationPushSettings))]
[JsonSerializable(typeof(NotificationDeviceRegistration))]
[JsonSerializable(typeof(NotificationSignal))]
public sealed partial class NotificationJsonContext : JsonSerializerContext;
