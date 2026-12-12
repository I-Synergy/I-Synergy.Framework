using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.UI.Abstractions.Services;
using ISynergy.Framework.UI.Options;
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
