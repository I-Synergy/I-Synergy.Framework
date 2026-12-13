using System.Text.Json.Serialization;

namespace NugetUnlister.Models;

/// <summary>
/// Source-generated JSON metadata so the NuGet index is read without reflection (trim and AOT safe).
/// </summary>
[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(NugetResponse))]
internal sealed partial class NugetJsonContext : JsonSerializerContext
{
}
