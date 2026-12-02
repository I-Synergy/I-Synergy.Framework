using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Core.Serializers;
using ISynergy.Framework.Core.Utilities;
using System.Text.Json;
using System.Text.Json.Serialization;

// Exercises the public surface of the libraries that are certified IsAotCompatible. Every check runs
// against a trimmed publish, so a member that the trimmer removed shows up here as an exception or a
// wrong value instead of a silent production failure.

var failures = new List<string>();

void Check(string name, Func<string?> test)
{
    try
    {
        var actual = test();
        Console.WriteLine($"  PASS  {name}{(actual is null ? "" : $" -> {actual}")}");
    }
    catch (Exception ex)
    {
        failures.Add($"{name}: {ex.GetType().Name}: {ex.Message}");
        Console.WriteLine($"  FAIL  {name}: {ex.GetType().Name}: {ex.Message}");
    }
}

void Expect(string name, string expected, Func<string?> test)
{
    try
    {
        var actual = test();
        if (actual == expected)
            Console.WriteLine($"  PASS  {name} -> {actual}");
        else
        {
            failures.Add($"{name}: expected '{expected}', got '{actual}'");
            Console.WriteLine($"  FAIL  {name}: expected '{expected}', got '{actual}'");
        }
    }
    catch (Exception ex)
    {
        failures.Add($"{name}: {ex.GetType().Name}: {ex.Message}");
        Console.WriteLine($"  FAIL  {name}: {ex.GetType().Name}: {ex.Message}");
    }
}

Console.WriteLine("Core: type activation");
Expect("CreateInstance<T>", "0", () => TypeActivator.CreateInstance<System.Text.StringBuilder>().Length.ToString());
Check("CreateInstance by name", () => TypeActivator.CreateInstance(typeof(System.Text.StringBuilder).AssemblyQualifiedName!).GetType().Name);

Console.WriteLine("Core: enum helpers");
Expect("GetUniqueFlags", "Active", () => string.Join(",", SmokeStatus.Active.GetUniqueFlags()));
Expect("ToList", "None,Active,Retired", () => string.Join(",", typeof(SmokeStatus).ToList()));
Expect("HasFlag composition", "Active,Retired", () => string.Join(",", (SmokeStatus.Active | SmokeStatus.Retired).GetFlags()));

Console.WriteLine("Core: JSON with a source-generated context (trim-safe path)");
var webOptions = DefaultJsonSerializers.WithContext(SmokeJsonContext.Default, web: true);
Check("Serialize enum as string", () =>
{
    var json = JsonSerializer.Serialize(new SmokePayload { Status = SmokeStatus.Active }, webOptions);
    return json.Contains("\"Active\"", StringComparison.Ordinal) ? "Active (string)" : $"unexpected: {json}";
});
Check("Round-trip", () =>
{
    var json = JsonSerializer.Serialize(new SmokePayload { Status = SmokeStatus.Retired }, webOptions);
    return JsonSerializer.Deserialize<SmokePayload>(json, webOptions)?.Status.ToString();
});

Console.WriteLine();
if (failures.Count == 0)
{
    Console.WriteLine("ALL TRIM SMOKE CHECKS PASSED");
    return 0;
}

Console.WriteLine($"{failures.Count} TRIM SMOKE CHECK(S) FAILED:");
foreach (var failure in failures)
    Console.WriteLine($"  - {failure}");
return 1;

public enum SmokeStatus { None = 0, Active = 1, Retired = 2 }

public sealed class SmokePayload
{
    public SmokeStatus Status { get; set; }
}

[JsonSerializable(typeof(SmokePayload))]
internal partial class SmokeJsonContext : JsonSerializerContext
{
}
