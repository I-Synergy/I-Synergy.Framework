using ISynergy.Framework.Core.Abstractions.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System.Text.Json.Serialization;

namespace ISynergy.Framework.Mvvm.ViewModels.Tests;

public sealed class CloneItem
{
    public string Name { get; set; } = string.Empty;
}

[JsonSerializable(typeof(CloneItem))]
internal sealed partial class CloneItemJsonContext : JsonSerializerContext
{
}

// The trim-safe constructors: the edit command must still work on a copy of the selected item.
[TestClass]
public class ViewModelCollectionCloneTests
{
    private static ICommonServices CommonServices()
    {
        var services = new Mock<ICommonServices>();
        services.SetupGet(s => s.MessengerService).Returns(Mock.Of<IMessengerService>());
        return services.Object;
    }

    private sealed class ContextViewModel : ViewModelSummary<CloneItem>
    {
        public ContextViewModel()
            : base(CommonServices(), NullLogger<ContextViewModel>.Instance, CloneItemJsonContext.Default)
        {
        }

        public CloneItem? Edited { get; private set; }

        public override Task AddAsync() => Task.CompletedTask;

        public override Task EditAsync(CloneItem e)
        {
            Edited = e;
            return Task.CompletedTask;
        }

        public override Task RemoveAsync(CloneItem e) => Task.CompletedTask;

        public override Task SearchAsync(object e) => Task.CompletedTask;
    }

    private sealed class DelegateViewModel : ViewModelBladeView<CloneItem>
    {
        public DelegateViewModel()
            : base(CommonServices(), NullLogger<DelegateViewModel>.Instance, item => new CloneItem { Name = item.Name + " (copy)" })
        {
        }

        public CloneItem? Edited { get; private set; }

        public override Task AddAsync() => Task.CompletedTask;

        public override Task EditAsync(CloneItem e)
        {
            Edited = e;
            return Task.CompletedTask;
        }

        public override Task RemoveAsync(CloneItem e) => Task.CompletedTask;

        public override Task SearchAsync(object e) => Task.CompletedTask;
    }

    [TestMethod]
    public async Task EditCommand_WithJsonContext_EditsACopy()
    {
        var viewModel = new ContextViewModel();
        var original = new CloneItem { Name = "a" };

        await viewModel.EditCommand.ExecuteAsync(original);

        Assert.IsNotNull(viewModel.Edited);
        Assert.AreNotSame(original, viewModel.Edited);
        Assert.AreEqual("a", viewModel.Edited.Name);
    }

    [TestMethod]
    public async Task EditCommand_WithCloneDelegate_UsesIt()
    {
        var viewModel = new DelegateViewModel();

        await viewModel.EditCommand.ExecuteAsync(new CloneItem { Name = "a" });

        Assert.AreEqual("a (copy)", viewModel.Edited?.Name);
    }
}
