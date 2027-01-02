using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.Mvvm.Enumerations;
using Moq;

namespace ISynergy.Framework.Mvvm.Extensions.Tests;

[TestClass]
public class MessageBoxButtonsExtensionsTests
{
    [TestMethod]
    [DataRow(MessageBoxButtons.OK, MessageBoxResults.OK)]
    [DataRow(MessageBoxButtons.OKCancel, MessageBoxResults.OK, MessageBoxResults.Cancel)]
    [DataRow(MessageBoxButtons.YesNo, MessageBoxResults.Yes, MessageBoxResults.No)]
    [DataRow(MessageBoxButtons.YesNoCancel, MessageBoxResults.Yes, MessageBoxResults.No, MessageBoxResults.Cancel)]
    public void EnsureOffers_AcceptsOnlyAnswersWithAButton(MessageBoxButtons buttons, params MessageBoxResults[] offered)
    {
        foreach (var result in Enum.GetValues<MessageBoxResults>())
        {
            if (result == MessageBoxResults.None || offered.Contains(result))
                buttons.EnsureOffers(result);
            else
                Assert.ThrowsExactly<ArgumentException>(() => buttons.EnsureOffers(result), $"{buttons} has no {result} button");
        }
    }

    [TestMethod]
    public async Task ShowMessageAsync_WithDefault_FallsBackToTheExistingMethod()
    {
        // An IDialogService written before the overload existed must keep working.
        var service = new Mock<IDialogService> { CallBase = true };
        service
            .Setup(x => x.ShowMessageAsync("message", "title", MessageBoxButtons.YesNo, NotificationTypes.Default))
            .ReturnsAsync(MessageBoxResults.Yes);

        var result = await service.Object.ShowMessageAsync("message", "title", MessageBoxButtons.YesNo, defaultResult: MessageBoxResults.No);

        Assert.AreEqual(MessageBoxResults.Yes, result);
    }
}
