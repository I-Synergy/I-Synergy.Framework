using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Globalization.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions;
using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using ISynergy.Framework.Mvvm.Commands;
using ISynergy.Framework.Mvvm.Extensions;
using ISynergy.Framework.Mvvm.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;
using ISynergy.Framework.Core.Serializers;
using ISynergy.Framework.Core.Utilities;
using ISynergy.Framework.Mathematics.Matrices;
using System.Text.Json;
using System.Text.Json.Serialization;
using ISynergy.Framework.TrimSmokeTests;

// Exercises the public surface of the libraries that are certified IsAotCompatible. Every check runs
// against a trimmed publish, so a member that the trimmer removed shows up here as an exception or a
// wrong value instead of a silent production failure.

var results = new SmokeResults();

void Check(string name, Func<string?> test)
{
    try
    {
        var actual = test();
        Console.WriteLine($"  PASS  {name}{(actual is null ? "" : $" -> {actual}")}");
    }
    catch (Exception ex)
    {
        results.Failures.Add($"{name}: {ex.GetType().Name}: {ex.Message}");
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
            results.Failures.Add($"{name}: expected '{expected}', got '{actual}'");
            Console.WriteLine($"  FAIL  {name}: expected '{expected}', got '{actual}'");
        }
    }
    catch (Exception ex)
    {
        results.Failures.Add($"{name}: {ex.GetType().Name}: {ex.Message}");
        Console.WriteLine($"  FAIL  {name}: {ex.GetType().Name}: {ex.Message}");
    }
}

Console.WriteLine("Core: type activation");
Expect("CreateInstance<T>", "0", () => TypeActivator.CreateInstance<System.Text.StringBuilder>().Length.ToString());
// The Type is only known at runtime here: CA2263 applies to compile-time types, and this scenario exists to exercise the non-generic overload.
Type runtimeType = new System.Text.StringBuilder().GetType();
Check("CreateInstance by runtime Type", () => TypeActivator.CreateInstance(runtimeType).GetType().Name);

Console.WriteLine("Core: enum helpers");
Expect("GetUniqueFlags", "Active", () => string.Join(",", SmokeStatus.Active.GetUniqueFlags()));
Expect("ToList", "None,Active,Retired", () => string.Join(",", typeof(SmokeStatus).ToList()));
Expect("HasFlag composition", "Active,Retired", () => string.Join(",", (SmokeStatus.Active | SmokeStatus.Retired).GetFlags()));

Console.WriteLine("Core: JSON with a source-generated context (trim-safe path)");
var webOptions = DefaultJsonSerializers.WithContext(SmokeJsonContext.Default, web: true);
// The metadata comes from the options that WithContext built, so each check still proves that those options resolve
// the source-generated type through the trimmed application (and a failure is reported by Check, not thrown here).
Check("Serialize enum as string", () =>
{
    var payloadInfo = webOptions.GetTypeInfo<SmokePayload>();
    var json = JsonSerializer.Serialize(new SmokePayload { Status = SmokeStatus.Active }, payloadInfo);
    return json.Contains("\"Active\"", StringComparison.Ordinal) ? "Active (string)" : $"unexpected: {json}";
});
Check("Round-trip", () =>
{
    var payloadInfo = webOptions.GetTypeInfo<SmokePayload>();
    var json = JsonSerializer.Serialize(new SmokePayload { Status = SmokeStatus.Retired }, payloadInfo);
    return JsonSerializer.Deserialize(json, payloadInfo)?.Status.ToString();
});

Console.WriteLine("Core: enum types known only at run time");
Expect("EnumUtility.GetValues", "None,Active,Retired", () => string.Join(",", EnumUtility.GetValues(typeof(SmokeStatus))));
Expect("EnumTypeRegistry", nameof(SmokeStatus), () =>
{
    EnumTypeRegistry.Register<SmokeStatus>();
    return EnumTypeRegistry.Resolve(typeof(SmokeStatus).FullName)?.Name;
});

Console.WriteLine("Mvvm: reflection that relies on the annotations of IViewModel / IView");
// SmokeViewModel.ExtraCommand is never read by any code, so it only survives trimming because IViewModel preserves the
// public properties of every implementation. This is what replaced the trim suppressions around command discovery.
Expect("ResetAllCommandStates reaches a command nothing references", "1", () =>
{
    var viewModel = new SmokeViewModel(new SmokeCommonServices());
    viewModel.ResetAllCommandStates();
    return viewModel.Notifications.ToString();
});
Expect("GetRelatedViewModel from a view instance", "SmokeViewModel", () => new SmokeView().GetRelatedViewModel());
Expect("Registered view types resolve by name", nameof(SmokeView), () =>
{
    ViewModelExtensions.RegisterViewType(typeof(SmokeView));
    return nameof(SmokeView).GetRelatedViewType()?.Name;
});
Expect("Collection view model edits a copy with source-generated metadata", "True:a", () =>
{
    var viewModel = new SmokeSummaryViewModel(new SmokeCommonServices());
    var original = new SmokeItem { Name = "a" };
    viewModel.EditCommand.ExecuteAsync(original).GetAwaiter().GetResult();
    return $"{!ReferenceEquals(original, viewModel.Edited)}:{viewModel.Edited?.Name}";
});

Console.WriteLine("Mathematics: element sizes (managed sizes, no reflection)");
Expect("GetNumberOfBytes primitive int[3]", "12", () => new int[3].GetNumberOfBytes().ToString());
Expect("GetNumberOfBytes enum array", "3", () => new SmokeMode[3].GetNumberOfBytes().ToString());
Expect("GetNumberOfBytes struct array (one bool per element)", "4", () => new SmokeFlag[4].GetNumberOfBytes().ToString());

Console.WriteLine();
if (results.Failures.Count == 0)
{
    Console.WriteLine("ALL TRIM SMOKE CHECKS PASSED");
    return 0;
}

Console.WriteLine($"{results.Failures.Count} TRIM SMOKE CHECK(S) FAILED:");
foreach (var failure in results.Failures)
    Console.WriteLine($"  - {failure}");
return 1;
