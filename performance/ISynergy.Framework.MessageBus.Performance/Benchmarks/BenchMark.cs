using BenchmarkDotNet.Attributes;
using ISynergy.Framework.MessageBus.Performance.Models;
using System.Text.Json;

namespace ISynergy.Framework.MessageBus.Performance.Benchmarks;

/// <summary>
/// Class BenchMark.
/// </summary>
[MemoryDiagnoser]
public class BenchMark
{
    /// <summary>
    /// The model under test, created once so the benchmark serializes real data.
    /// </summary>
    private readonly TestModel _model = GetTestObject(Array.Empty<byte>());


    /// <summary>
    /// Initializes a new instance of the <see cref="BenchMark"/> class.
    /// </summary>
    public BenchMark()
    {
    }

    /// <summary>
    /// Gets the test object.
    /// </summary>
    /// <param name="file">The file.</param>
    /// <returns>TestModel.</returns>
    public static TestModel GetTestObject(byte[] file)
    {
        TestModel result = new()
        {
            Id = Guid.NewGuid(),
            Description = "Description",
            Number = 1,
            Data = file,
            Exception = new ArgumentException($"Test exception")
        };

        return result;
    }

    /// <summary>
    /// Jsons this instance.
    /// </summary>
    private static readonly BenchMarkJsonContext JsonContext = new(new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true
    });

    [Benchmark(Baseline = true)]
    public void Json()
    {
        string result = JsonSerializer.Serialize(_model, JsonContext.TestModel);
        JsonSerializer.Deserialize(result, JsonContext.TestModel);
    }
}
