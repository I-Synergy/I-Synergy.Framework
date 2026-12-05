using System.Text.Json.Serialization;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

/// <summary>
/// Source-generated JSON metadata for the smoke types, so serialization needs no reflection.
/// </summary>
[JsonSerializable(typeof(SmokePreferences))]
public partial class SmokeJsonContext : JsonSerializerContext
{
}
