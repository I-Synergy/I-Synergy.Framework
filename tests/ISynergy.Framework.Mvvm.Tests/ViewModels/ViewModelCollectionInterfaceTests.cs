using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace ISynergy.Framework.Mvvm.ViewModels.Tests;

// Views bind the commands of a collection view model through the non-generic interface.
[TestClass]
public class ViewModelCollectionInterfaceTests
{
    private static ICommonServices CommonServices()
    {
        var services = new Mock<ICommonServices>();
        services.SetupGet(s => s.MessengerService).Returns(Mock.Of<IMessengerService>());
        return services.Object;
    }

    private sealed class ItemsViewModel : ViewModelSummary<CloneItem>
    {
        public ItemsViewModel()
            : base(CommonServices(), NullLogger<ItemsViewModel>.Instance, CloneItemJsonContext.Default)
        {
        }

        public override Task AddAsync() => Task.CompletedTask;

        public override Task EditAsync(CloneItem e) => Task.CompletedTask;

        public override Task RemoveAsync(CloneItem e) => Task.CompletedTask;

        public override Task SearchAsync(object e) => Task.CompletedTask;
    }

    [TestMethod]
    public void CollectionViewModel_ExposesItsCommandsWithoutTheItemType()
    {
        var viewModel = new ItemsViewModel();

        ICollectionViewModel collection = viewModel;

        Assert.AreSame(viewModel.AddCommand, collection.AddCommand);
        Assert.AreSame(viewModel.EditCommand, collection.EditCommand);
        Assert.AreSame(viewModel.DeleteCommand, collection.DeleteCommand);
        Assert.AreSame(viewModel.RefreshCommand, collection.RefreshCommand);
    }
}
