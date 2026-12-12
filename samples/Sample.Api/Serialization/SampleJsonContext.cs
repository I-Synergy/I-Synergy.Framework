using Sample.Api.Entities;
using Sample.Api.Models;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sample.Api.Serialization;

/// <summary>
/// Source-generated JSON metadata for the types the sample endpoints read and write. Passed to
/// <c>ConfigureDefaultJsonSerialization</c>, so serialization needs no reflection.
/// </summary>
/// <remarks>
/// Every type returned or accepted by an endpoint must be listed here. The web naming policy is set on the context
/// because source-generated metadata does not pick up naming from the runtime options.
/// </remarks>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(TestEntity))]
[JsonSerializable(typeof(List<TestEntity>))]
[JsonSerializable(typeof(WeatherForecast[]))]
internal sealed partial class SampleJsonContext : JsonSerializerContext
{
}
