using ISynergy.Framework.Core.Enumerations;
using System.Text.Json.Serialization;

namespace ISynergy.Framework.UI.Serialization;

/// <summary>
/// Source-generated JSON metadata for the non-primitive types the framework stores in preferences by default:
/// <see cref="List{T}"/> of <see cref="string"/> and <see cref="Themes"/>. Both are written without custom options,
/// so the stored representation is a JSON array and an enum number.
/// </summary>
[JsonSerializable(typeof(List<string>))]
[JsonSerializable(typeof(Themes))]
internal sealed partial class PreferencesJsonContext : JsonSerializerContext;
