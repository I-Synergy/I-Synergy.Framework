using System.Text.Json.Serialization;

namespace ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;

/// <summary>
/// Source-generated JSON metadata for the smoke types, so serialization needs no reflection.
/// </summary>
[JsonSerializable(typeof(SmokePreferences))]
public partial class SmokeJsonContext : JsonSerializerContext
{
}
