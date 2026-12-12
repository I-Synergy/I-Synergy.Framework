using System.Text.Json.Serialization;
using Sample.MessageBus.Models;

namespace Sample.MessageBus.Subscriber;

/// <summary>
/// Source-generated JSON metadata for the messages this subscriber receives. Passing its type info to
/// <c>AddAzureMessageBusSubscribeIntegration</c> keeps the subscriber on the AOT-safe deserialization path.
/// </summary>
[JsonSerializable(typeof(TestDataModel))]
internal partial class SubscriberJsonContext : JsonSerializerContext
{
}
