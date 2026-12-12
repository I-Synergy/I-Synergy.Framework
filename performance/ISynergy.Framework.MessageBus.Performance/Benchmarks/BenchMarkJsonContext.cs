using ISynergy.Framework.MessageBus.Performance.Models;
using System.Text.Json.Serialization;

namespace ISynergy.Framework.MessageBus.Performance.Benchmarks;

/// <summary>
/// Source-generated JSON metadata for the benchmark (trim and AOT safe). The model's
/// <see cref="TestModel.Exception"/> property is typed <see cref="object"/>, so the runtime type is registered too.
/// </summary>
[JsonSerializable(typeof(TestModel))]
[JsonSerializable(typeof(ArgumentException))]
internal sealed partial class BenchMarkJsonContext : JsonSerializerContext
{
}
