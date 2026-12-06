using ISynergy.Framework.Core.Abstractions.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace ISynergy.Framework.UI.ViewModels;

/// <summary>
/// Tests for <see cref="BladeHostViewModel"/>: the shell-level owner of the blade pane that owns no items.
/// </summary>
[TestClass]
public class BladeHostViewModelTests
{
    private static BladeHostViewModel Create()
    {
        var commonServices = new Mock<ICommonServices>();
        commonServices.SetupGet(s => s.MessengerService).Returns(Mock.Of<IMessengerService>());

        return new BladeHostViewModel(commonServices.Object, NullLogger<BladeHostViewModel>.Instance);
    }

    [TestMethod]
    public void Constructor_Default_HasEmptyBladesAndNoItems()
    {
        using var host = Create();

        Assert.IsNotNull(host.Blades);
        Assert.IsEmpty(host.Blades);
        Assert.IsNotNull(host.Items);
        Assert.IsEmpty(host.Items);
        Assert.IsFalse(host.IsPaneVisible);
    }

    [TestMethod]
    public async Task ItemOperations_AnyItem_CompleteWithoutChangingItems()
    {
        using var host = Create();
        var item = new object();

        await host.AddAsync();
        await host.EditAsync(item);
        await host.RemoveAsync(item);
        await host.SearchAsync("term");

        Assert.IsEmpty(host.Items!);
    }

    [TestMethod]
    public async Task EditCommand_AnyItem_ExecutesWithoutCloning()
    {
        using var host = Create();

        Assert.IsTrue(host.EditCommand.CanExecute(new object()));
        await host.EditCommand.ExecuteAsync(new object());

        Assert.IsEmpty(host.Items!);
    }

    [TestMethod]
    public async Task InitializeAsync_Default_RefreshesToAnEmptyInitializedHost()
    {
        using var host = Create();

        await host.InitializeAsync();

        Assert.IsTrue(host.IsInitialized);
        Assert.IsEmpty(host.Items!);
    }
}
