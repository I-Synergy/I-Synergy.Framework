using ISynergy.Framework.Core.Abstractions;
using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Messages;
using ISynergy.Framework.Core.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace ISynergy.Framework.Mvvm.ViewModels.Tests;

/// <summary>
/// Tests the sign-in handling of <see cref="ViewModel"/>, which reinitializes the view model when a user signs in.
/// </summary>
[TestClass]
public class ViewModelUserSignedInTests
{
    public TestContext TestContext { get; set; } = null!;

    private sealed class FailingInitializeViewModel : ViewModel
    {
        public FailingInitializeViewModel(ICommonServices commonServices, ILogger<ViewModel> logger)
            : base(commonServices, logger)
        {
        }

        public override Task InitializeAsync() => throw new InvalidOperationException("Initialization failed");
    }

    [TestMethod]
    public async Task UserSignedIn_InitializationFails_ErrorIsLoggedInsteadOfLeftUnobserved()
    {
        // Arrange
        var messenger = new MessengerService(NullLogger<MessengerService>.Instance);
        var commonServices = new Mock<ICommonServices>();
        commonServices.SetupGet(s => s.MessengerService).Returns(messenger);

        var logger = new Mock<ILogger<ViewModel>>();
        var errorLogged = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        logger
            .Setup(l => l.Log(
                LogLevel.Error,
                It.IsAny<EventId>(),
                It.IsAny<It.IsAnyType>(),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()))
            .Callback(() => errorLogged.TrySetResult(true));

        var viewModel = new FailingInitializeViewModel(commonServices.Object, logger.Object);

        // Act
        messenger.Send(new UserSignedInMessage(new Mock<IProfile>().Object));
        await errorLogged.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.CancellationToken);

        // Assert
        Assert.IsTrue(errorLogged.Task.IsCompleted, "The failed reinitialization was not logged.");
        GC.KeepAlive(viewModel);
    }
}
