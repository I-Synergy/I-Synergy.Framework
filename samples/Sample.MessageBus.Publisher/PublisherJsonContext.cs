using System.Text.Json.Serialization;
using Sample.MessageBus.Models;

namespace Sample.MessageBus.Publisher;

/// <summary>
/// Source-generated JSON metadata for the messages this publisher sends. Passing its type info to
/// <c>AddAzureMessageBusPublishIntegration</c> keeps the publisher on the AOT-safe serialization path.
/// </summary>
[JsonSerializable(typeof(TestDataModel))]
internal partial class PublisherJsonContext : JsonSerializerContext
{
}
