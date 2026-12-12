using Microsoft.AspNetCore.Mvc;
using System.Text.Json.Serialization;

namespace ISynergy.Framework.AspNetCore.Serialization;

/// <summary>
/// Source-generated JSON metadata for the problem details written by the framework's exception handler,
/// so the response can be serialized without reflection.
/// </summary>
[JsonSerializable(typeof(ProblemDetails))]
internal sealed partial class ProblemDetailsJsonContext : JsonSerializerContext
{
}
