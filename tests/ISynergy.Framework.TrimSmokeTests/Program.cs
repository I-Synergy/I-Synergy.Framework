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

public enum SmokeMode : byte { None = 0, On = 1, Off = 2 }

public struct SmokeFlag
{
    public bool Flag;
}

public sealed class SmokePayload
{
    public SmokeStatus Status { get; set; }
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true)]
[JsonSerializable(typeof(SmokePayload))]
[JsonSerializable(typeof(SmokeItem))]
internal partial class SmokeJsonContext : JsonSerializerContext
{
}

public sealed class SmokeItem
{
    public string Name { get; set; } = string.Empty;
}

public sealed class SmokeViewModel : ViewModel
{
    public SmokeViewModel(ICommonServices commonServices)
        : base(commonServices, NullLogger<SmokeViewModel>.Instance)
    {
        var command = new AsyncRelayCommand(() => Task.CompletedTask);
        command.CanExecuteChanged += (_, _) => Notifications++;
        ExtraCommand = command;
    }

    public int Notifications { get; private set; }

    public AsyncRelayCommand ExtraCommand { get; }
}

public sealed class SmokeSummaryViewModel : ViewModelSummary<SmokeItem>
{
    public SmokeSummaryViewModel(ICommonServices commonServices)
        : base(commonServices, NullLogger<SmokeSummaryViewModel>.Instance, SmokeJsonContext.Default)
    {
    }

    public SmokeItem? Edited { get; private set; }

    public override Task AddAsync() => Task.CompletedTask;

    public override Task EditAsync(SmokeItem e)
    {
        Edited = e;
        return Task.CompletedTask;
    }

    public override Task RemoveAsync(SmokeItem e) => Task.CompletedTask;

    public override Task SearchAsync(object e) => Task.CompletedTask;
}

public sealed class SmokeView : IView
{
    public IViewModel ViewModel { get; set; } = null!;

    public bool IsEnabled { get; set; }

    public void Dispose()
    {
    }
}

public sealed class SmokeCommonServices : ICommonServices
{
    public ILanguageService LanguageService => null!;
    public IInfoService InfoService => null!;
    public IBusyService BusyService => null!;
    public IMessengerService MessengerService { get; } = new SmokeMessenger();
    public IExceptionHandlerService ExceptionHandlerService => null!;
    public void RestartApplication() { }
    public void QuitApplication() { }
}

public sealed class SmokeMessenger : IMessengerService
{
    public void Register<TMessage>(object recipient, Action<TMessage> action, bool keepTargetAlive = false) { }
    public void Register<TMessage>(object recipient, object token, Action<TMessage> action, bool keepTargetAlive = false) { }
    public void Register<TMessage>(object recipient, object token, bool receiveDerivedMessagesToo, Action<TMessage> action, bool keepTargetAlive = false) { }
    public void Register<TMessage>(object recipient, bool receiveDerivedMessagesToo, Action<TMessage> action, bool keepTargetAlive = false) { }
    public void Send<TMessage>(TMessage message) { }
    public void Send<TMessage, TTarget>(TMessage message) { }
    public void Send<TMessage>(TMessage message, object token) { }
    public void Unregister(object recipient) { }
    public void Unregister<TMessage>(object recipient) { }
    public void Unregister<TMessage>(object recipient, object token) { }
    public void Unregister<TMessage>(object recipient, Action<TMessage> action) { }
    public void Unregister<TMessage>(object recipient, object token, Action<TMessage> action) { }
}
