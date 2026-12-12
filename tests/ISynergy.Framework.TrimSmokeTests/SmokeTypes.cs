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

namespace ISynergy.Framework.TrimSmokeTests;

[Flags]
public enum SmokeStatus { None = 0, Active = 1, Retired = 2 }

public enum SmokeMode : byte { None = 0, On = 1, Off = 2 }

public struct SmokeFlag
{
    public bool Flag { get; set; }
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
