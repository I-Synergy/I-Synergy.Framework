using System.Text.Json.Serialization;

namespace ISynergy.Framework.MessageBus.RabbitMQ.Tests.Fixtures;

/// <summary>
/// Source-generated serializer context for the AOT registration tests.
/// </summary>
[JsonSerializable(typeof(TestMessage))]
internal partial class TestJsonContext : JsonSerializerContext
{
}
