using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.Mvvm.Commands;
using ISynergy.Framework.UI.Abstractions.Services;
using ISynergy.Framework.UI.Options;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace ISynergy.Framework.UI.Blazor.Tests.Application;

/// <summary>
/// Tests for the environment initialization of the Blazor <see cref="ISynergy.Framework.UI.Application"/> base class.
/// </summary>
[TestClass]
[DoNotParallelize]
public class ApplicationTests
{
    public TestContext TestContext { get; set; } = null!;

    private const string EnvironmentVariable = "Environment";

    private sealed class TestApplication : ISynergy.Framework.UI.Application
    {
        public TestApplication(IConfiguration configuration, IExceptionHandlerService? exceptionHandler = null, IApplicationLifecycleService? lifecycleService = null)
            : base(
                CreateCommonServices(),
                new ApplicationServices(
                    CreateSettingsService(),
                    Mock.Of<IDialogService>(),
                    Mock.Of<INavigationService>(),
                    lifecycleService ?? Mock.Of<IApplicationLifecycleService>()),
                exceptionHandler ?? Mock.Of<IExceptionHandlerService>(),
                Mock.Of<IMessengerService>(),
                Microsoft.Extensions.Options.Options.Create(new ApplicationFeatures()),
                configuration,
                NullLogger<ISynergy.Framework.UI.Application>.Instance)
        {
        }

        protected override Task InitializeApplicationAsync() => Task.CompletedTask;

        public void RaiseUnobserved(UnobservedTaskExceptionEventArgs e) => TaskScheduler_UnobservedTaskException(this, e);

        public void RaiseUnhandled(Exception exception) => CurrentDomain_UnhandledException(this, new UnhandledExceptionEventArgs(exception, false));

        private static ICommonServices CreateCommonServices()
        {
            var commonServices = new Mock<ICommonServices>();
            commonServices.SetupGet(s => s.BusyService).Returns(Mock.Of<IBusyService>());
            return commonServices.Object;
        }

        private static ISettingsService CreateSettingsService()
        {
            var settings = new Mock<ISettingsService>();
            settings.SetupGet(s => s.LocalSettings).Returns(Mock.Of<ILocalSettings>());
            return settings.Object;
        }
    }

    private static IConfiguration Configuration(string? environment) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(environment is null
                ? new Dictionary<string, string?>()
                : new Dictionary<string, string?> { [EnvironmentVariable] = environment })
            .Build();

    private static string? WithEnvironment(string? initial, Func<string?> act)
    {
        var original = Environment.GetEnvironmentVariable(EnvironmentVariable);

        try
        {
            Environment.SetEnvironmentVariable(EnvironmentVariable, initial);
            return act();
        }
        finally
        {
            Environment.SetEnvironmentVariable(EnvironmentVariable, original);
        }
    }

    [TestMethod]
    public void Dispose_UnsubscribesFromApplicationLoaded()
    {
        // Arrange
        var lifecycleService = new Mock<IApplicationLifecycleService>();
        var application = new TestApplication(Configuration(null), lifecycleService: lifecycleService.Object);
        lifecycleService.VerifyAdd(s => s.ApplicationLoaded += It.IsAny<EventHandler<EventArgs>>(), Times.Once);

        // Act
        application.Dispose();

        // Assert
        lifecycleService.VerifyRemove(s => s.ApplicationLoaded -= It.IsAny<EventHandler<EventArgs>>(), Times.Once);
    }

    [TestMethod]
    public async Task Exceptions_TwoCircuits_ReachOnlyTheApplicationThatRaisedThem()
    {
        // Every circuit of Blazor Server has a dispatcher with a synchronization context of its own.
        var firstDispatcher = Dispatcher.CreateDefault();
        var secondDispatcher = Dispatcher.CreateDefault();
        var firstHandler = new Mock<IExceptionHandlerService>();
        var secondHandler = new Mock<IExceptionHandlerService>();
        using var first = await firstDispatcher.InvokeAsync(() => new TestApplication(Configuration(null), firstHandler.Object));
        using var second = await secondDispatcher.InvokeAsync(() => new TestApplication(Configuration(null), secondHandler.Object));

        var thrown = new InvalidOperationException("thrown in the first circuit");
        var command = new InvalidOperationException("thrown by a command in the first circuit");

        await firstDispatcher.InvokeAsync(() =>
        {
            try
            {
                throw thrown;
            }
            catch (InvalidOperationException)
            {
                // The first-chance event has been raised.
            }

            new RelayCommand(() => throw command).Execute(null);
        });

        firstHandler.Verify(h => h.HandleException(thrown), Times.Once);
        firstHandler.Verify(h => h.HandleException(command), Times.AtLeastOnce);
        secondHandler.Verify(h => h.HandleException(It.IsAny<Exception>()), Times.Never);
    }

    [TestMethod]
    public async Task UnobservedAndUnhandledExceptions_OutsideTheCircuit_DoNotReachTheExceptionHandler()
    {
        var dispatcher = Dispatcher.CreateDefault();
        var handler = new Mock<IExceptionHandlerService>();
        using var application = await dispatcher.InvokeAsync(() => new TestApplication(Configuration(null), handler.Object));
        var unobserved = new UnobservedTaskExceptionEventArgs(new AggregateException(new InvalidOperationException("unobserved")));

        // The runtime raises these events on a thread without the synchronization context of the circuit.
        await Task.Run(() =>
        {
            application.RaiseUnobserved(unobserved);
            application.RaiseUnhandled(new InvalidOperationException("unhandled"));
        }, TestContext.CancellationToken);

        Assert.IsTrue(unobserved.Observed);
        handler.Verify(h => h.HandleException(It.IsAny<Exception>()), Times.Never);
    }

    [TestMethod]
    public void UnobservedAndUnhandledExceptions_NoSynchronizationContext_ReachTheExceptionHandler()
    {
        var handler = new Mock<IExceptionHandlerService>();
        using var application = new TestApplication(Configuration(null), handler.Object);
        var unobserved = new UnobservedTaskExceptionEventArgs(new AggregateException(new InvalidOperationException("unobserved")));
        var unhandled = new InvalidOperationException("unhandled");

        application.RaiseUnobserved(unobserved);
        application.RaiseUnhandled(unhandled);

        Assert.IsTrue(unobserved.Observed);
        handler.Verify(h => h.HandleException(unobserved.Exception), Times.Once);
        handler.Verify(h => h.HandleException(unhandled), Times.Once);
    }

    [TestMethod]
    public void Exceptions_NoSynchronizationContext_ReachTheApplication()
    {
        // Blazor WebAssembly: one user, and no synchronization context.
        Assert.IsNull(SynchronizationContext.Current);
        var handler = new Mock<IExceptionHandlerService>();
        using var application = new TestApplication(Configuration(null), handler.Object);
        var thrown = new InvalidOperationException("thrown without a synchronization context");

        try
        {
            throw thrown;
        }
        catch (InvalidOperationException)
        {
            // The first-chance event has been raised.
        }

        handler.Verify(h => h.HandleException(thrown), Times.Once);
    }

    [TestMethod]
    public void Constructor_EnvironmentInConfiguration_SetsTheNormalizedEnvironmentVariable()
    {
        var result = WithEnvironment(null, () =>
        {
            using var application = new TestApplication(Configuration("deVELOPment"));
            return Environment.GetEnvironmentVariable(EnvironmentVariable);
        });

        Assert.AreEqual("Development", result);
    }

    [TestMethod]
    public void Constructor_UpperCaseEnvironmentInConfiguration_IsNormalizedToTitleCase()
    {
        var result = WithEnvironment(null, () =>
        {
            using var application = new TestApplication(Configuration("PRODUCTION"));
            return Environment.GetEnvironmentVariable(EnvironmentVariable);
        });

        Assert.AreEqual("Production", result);
    }

    [TestMethod]
    public void Constructor_NoEnvironmentInConfiguration_LeavesTheEnvironmentVariableUnchanged()
    {
        var result = WithEnvironment("Staging", () =>
        {
            using var application = new TestApplication(Configuration(null));
            return Environment.GetEnvironmentVariable(EnvironmentVariable);
        });

        Assert.AreEqual("Staging", result);
    }

    [TestMethod]
    public void Constructor_EmptyEnvironmentInConfiguration_LeavesTheEnvironmentVariableUnchanged()
    {
        var result = WithEnvironment("Staging", () =>
        {
            using var application = new TestApplication(Configuration(string.Empty));
            return Environment.GetEnvironmentVariable(EnvironmentVariable);
        });

        Assert.AreEqual("Staging", result);
    }
}
