using System.Text.Json.Serialization;

namespace ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;

/// <summary>
/// The application's own source-generated JSON metadata, supplied to the settings service for its additional types.
/// </summary>
[JsonSerializable(typeof(SmokeAppInfo))]
public partial class SmokeAppJsonContext : JsonSerializerContext
{
}
