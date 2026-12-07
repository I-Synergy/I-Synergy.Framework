using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sample.Blazor.UI.Tests;

/// <summary>
/// Source-generated metadata for the browser measurements that the tests read back as <see cref="JsonElement"/>,
/// so that no reflection-based serialization is needed.
/// </summary>
[JsonSerializable(typeof(JsonElement))]
internal sealed partial class BrowserJsonContext : JsonSerializerContext;
