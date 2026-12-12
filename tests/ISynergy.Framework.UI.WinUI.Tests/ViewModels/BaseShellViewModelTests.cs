using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Models;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.UI.ViewModels.Base;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;

namespace ISynergy.Framework.UI.ViewModels;

[TestClass]
[OSCondition(OperatingSystems.Windows)]
public partial class BaseShellViewModelTests
{
    public TestContext TestContext { get; set; } = null!;

    private static ICommonServices CreateCommonServices()
    {
        var commonServices = new Mock<ICommonServices>();
        commonServices.SetupGet(c => c.MessengerService).Returns(Mock.Of<IMessengerService>());
        return commonServices.Object;
    }

    private sealed partial class TestShellViewModel()
        : BaseShellViewModel(
            CreateCommonServices(),
            Mock.Of<IDialogService>(),
            Mock.Of<INavigationService>(),
            Mock.Of<ISettingsService>(),
            Mock.Of<IThemeService>(),
            NullLogger<BaseShellViewModel>.Instance)
    {
        public TaskCompletionSource<NavigationItem> Edited { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override Task ShellLoadedAsync() => Task.CompletedTask;

        public override Task InitializeFirstRunAsync() => Task.CompletedTask;

        protected override Task OpenSettingsAsync() => Task.CompletedTask;

        protected override Task OpenBackgroundAsync() => Task.CompletedTask;

        protected override Task SignOutAsync() => Task.CompletedTask;

        public override Task EditAsync(NavigationItem e)
        {
            Edited.TrySetResult(e);
            return Task.CompletedTask;
        }
    }

    [TestMethod]
    public void Constructor_CreatesEmptyNavigationItemLists()
    {
        using var viewModel = new TestShellViewModel();

        Assert.IsNotNull(viewModel.PrimaryItems);
        Assert.IsNotNull(viewModel.SecondaryItems);
        Assert.IsEmpty(viewModel.PrimaryItems);
        Assert.IsEmpty(viewModel.SecondaryItems);
    }

    [TestMethod]
    public async Task EditCommand_Execute_PassesTheSameNavigationItemToEdit()
    {
        using var viewModel = new TestShellViewModel();
        var item = new NavigationItem("Home", "Home", string.Empty, Mock.Of<System.Windows.Input.ICommand>());

        viewModel.EditCommand.Execute(item);

        var edited = await viewModel.Edited.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.CancellationToken);
        Assert.AreSame(item, edited);
    }
}
