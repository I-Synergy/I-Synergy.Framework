using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Enumerations;
using ISynergy.Framework.UI.Services;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Moq;

namespace ISynergy.Framework.UI.Blazor.Tests.Services;

/// <summary>
/// Tests the interop error handling of <see cref="ThemeService"/>.
/// </summary>
[TestClass]
public class ThemeServiceTests
{
    private static ThemeService CreateService(Exception interopFailure, Mock<ILogger<ThemeService>> logger)
    {
        var localSettings = new Mock<ILocalSettings>();
        localSettings.SetupProperty(s => s.Theme, Themes.Light);
        localSettings.SetupProperty(s => s.Color, "#0078D7");

        var settingsService = new Mock<ISettingsService>();
        settingsService.SetupGet(s => s.LocalSettings).Returns(localSettings.Object);

        var jsRuntime = new Mock<IJSRuntime>();
        jsRuntime
            .Setup(j => j.InvokeAsync<IJSObjectReference>(It.IsAny<string>(), It.IsAny<object?[]>()))
            .Throws(interopFailure);

        return new ThemeService(settingsService.Object, jsRuntime.Object, logger.Object);
    }

    private static Mock<ILogger<ThemeService>> CreateLogger(TaskCompletionSource<bool> reported, LogLevel[] levels)
    {
        var logger = new Mock<ILogger<ThemeService>>();
        logger
            .Setup(l => l.Log(
                It.IsIn(levels),
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()))
            .Callback(() => reported.TrySetResult(true));

        return logger;
    }

    [TestMethod]
    public async Task ApplyTheme_JavaScriptDisconnected_IsLoggedInsteadOfLeftUnobserved()
    {
        // Arrange
        var reported = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var logger = CreateLogger(reported, [LogLevel.Debug, LogLevel.Error]);
        var service = CreateService(new JSDisconnectedException("The JavaScript runtime is disconnected."), logger);

        // Act
        service.ApplyTheme();
        await Task.WhenAny(reported.Task, Task.Delay(TimeSpan.FromSeconds(5)));

        // Assert
        Assert.IsTrue(reported.Task.IsCompleted, "The interop failure was not reported.");
    }

    [TestMethod]
    public async Task ApplyTheme_UnexpectedFailure_IsLoggedAsAnError()
    {
        // Arrange
        var reported = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var logger = CreateLogger(reported, [LogLevel.Error]);
        var service = CreateService(new InvalidOperationException("The theme could not be applied."), logger);

        // Act
        service.ApplyTheme();
        await Task.WhenAny(reported.Task, Task.Delay(TimeSpan.FromSeconds(5)));

        // Assert
        Assert.IsTrue(reported.Task.IsCompleted, "The unexpected failure was not logged as an error.");
    }
}
