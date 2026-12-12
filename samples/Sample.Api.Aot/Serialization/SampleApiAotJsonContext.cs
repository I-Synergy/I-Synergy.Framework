using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Sample.Api.Aot.Models;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sample.Api.Aot.Serialization;

/// <summary>
/// Source-generated JSON metadata for every type the endpoints read or write, and for the problem details written
/// for validation failures. Passed to <c>ConfigureDefaultJsonSerialization</c>, so serialization needs no reflection.
/// </summary>
/// <remarks>
/// A type that is missing here fails at run time under Native AOT, so each new endpoint type must be added.
/// </remarks>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(WeatherForecast[]))]
[JsonSerializable(typeof(ItemModel))]
[JsonSerializable(typeof(CreateItemRequest))]
[JsonSerializable(typeof(ProblemDetails))]
[JsonSerializable(typeof(HttpValidationProblemDetails))]
internal sealed partial class SampleApiAotJsonContext : JsonSerializerContext
{
}
