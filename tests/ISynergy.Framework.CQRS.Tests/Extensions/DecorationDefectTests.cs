using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.CQRS.Abstractions.Commands;
using ISynergy.Framework.CQRS.Abstractions.Dispatchers;
using ISynergy.Framework.CQRS.Commands;
using ISynergy.Framework.CQRS.Decorators;
using ISynergy.Framework.CQRS.Dispatchers;
using ISynergy.Framework.CQRS.Messages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.CQRS.Extensions;

/// <summary>
/// Tests that decorators are applied once, that the container owns the inner handler, and that a cancelled
/// command is not logged as an error.
/// </summary>
[TestClass]
[RequiresUnreferencedCode("The decorator registrations are documented as not trim or AOT compatible.")]
[RequiresDynamicCode("The decorator registrations are documented as not trim or AOT compatible.")]
public class DecorationDefectTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task AddCQRSLogging_CalledTwice_LogsEachCommandOnce()
    {
        var logger = new RecordingLogger<LoggingCommandHandlerDecorator<DecorationCommand>>();
        var services = CreateServices(logger);
        services.AddScoped<ICommandHandler<DecorationCommand>, DecorationCommandHandler>();
        services.AddCQRSLogging();
        services.AddCQRSLogging();

        using var provider = services.BuildServiceProvider();
        await provider.GetRequiredService<ICommandDispatcher>().DispatchAsync(new DecorationCommand(), TestContext.CancellationToken);

        Assert.AreEqual(1, logger.CountOf("Handling command"));
    }

    [TestMethod]
    public async Task AddCQRSLogging_HandlerRegisteredTwice_LogsEachCommandOnce()
    {
        var logger = new RecordingLogger<LoggingCommandHandlerDecorator<DecorationCommand>>();
        var services = CreateServices(logger);
        services.AddScoped<ICommandHandler<DecorationCommand>, DecorationCommandHandler>();
        services.AddScoped<ICommandHandler<DecorationCommand>, DecorationCommandHandler>();
        services.AddCQRSLogging();

        using var provider = services.BuildServiceProvider();
        await provider.GetRequiredService<ICommandDispatcher>().DispatchAsync(new DecorationCommand(), TestContext.CancellationToken);

        Assert.AreEqual(1, logger.CountOf("Handling command"));
    }

    [TestMethod]
    public async Task AddCommandNotifications_CalledTwice_SendsOneNotification()
    {
        var messenger = new Mock<IMessengerService>();
        var services = new ServiceCollection();
        services.AddSingleton(messenger.Object);
        services.AddLogging();
        services.AddCQRS();
        services.AddScoped<ICommandHandler<DecorationCommand>, DecorationCommandHandler>();
        services.AddCommandNotifications();
        services.AddCommandNotifications();

        using var provider = services.BuildServiceProvider();
        await provider.GetRequiredService<ICommandDispatcher>().DispatchAsync(new DecorationCommand(), TestContext.CancellationToken);

        messenger.Verify(m => m.Send(It.IsAny<CommandMessage<string>>()), Times.Once);
    }

    [TestMethod]
    public async Task AddCQRSLogging_InnerHandlerIsDisposedWithTheScope()
    {
        var logger = new RecordingLogger<LoggingCommandHandlerDecorator<DisposableCommand>>();
        var services = new ServiceCollection();
        services.AddSingleton<ILogger<LoggingCommandHandlerDecorator<DisposableCommand>>>(logger);
        DisposableCommandHandler? created = null;
        services.AddScoped<ICommandHandler<DisposableCommand>>(_ => created = new DisposableCommandHandler());
        services.AddCQRSLogging();

        using var provider = services.BuildServiceProvider();
        using (var scope = provider.CreateScope())
        {
            _ = scope.ServiceProvider.GetRequiredService<ICommandHandler<DisposableCommand>>();
        }

        Assert.IsNotNull(created);
        Assert.IsTrue(created.IsDisposed, "The container must dispose the handler it created.");
    }

    [TestMethod]
    public async Task CommandDispatcher_WhenHandlerIsCancelled_DoesNotLogAnError()
    {
        var logger = new Mock<ILogger<CommandDispatcher>>();
        var services = new ServiceCollection();
        services.AddScoped<ICommandHandler<DecorationCommand>, CancellingCommandHandler>();
        var dispatcher = new CommandDispatcher(services.BuildServiceProvider(), logger.Object);
        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => dispatcher.DispatchAsync(new DecorationCommand(), cancellationTokenSource.Token));

        logger.Verify(
            x => x.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Never);
    }

    private static ServiceCollection CreateServices(RecordingLogger<LoggingCommandHandlerDecorator<DecorationCommand>> logger)
    {
        var services = new ServiceCollection();
        services.AddSingleton<ILogger<LoggingCommandHandlerDecorator<DecorationCommand>>>(logger);
        services.AddScoped<ICommandDispatcher, CommandDispatcher>();
        services.AddLogging();
        return services;
    }

    public sealed record DecorationCommand : ICommand;

    private sealed class DecorationCommandHandler : ICommandHandler<DecorationCommand>
    {
        public Task HandleAsync(DecorationCommand command, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    public sealed record DisposableCommand : ICommand;

    private sealed class DisposableCommandHandler : ICommandHandler<DisposableCommand>, IDisposable
    {
        public bool IsDisposed { get; private set; }

        public Task HandleAsync(DisposableCommand command, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public void Dispose() => IsDisposed = true;
    }

    private sealed class CancellingCommandHandler : ICommandHandler<DecorationCommand>
    {
        public Task HandleAsync(DecorationCommand command, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }

    /// <summary>
    /// A logger that keeps the formatted message of every entry.
    /// </summary>
    private sealed class RecordingLogger<T> : ILogger<T>
    {
        private readonly List<string> _messages = [];

        public int CountOf(string text) => _messages.Count(m => m.Contains(text, StringComparison.Ordinal));

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            _messages.Add(formatter(state, exception));
    }
}
