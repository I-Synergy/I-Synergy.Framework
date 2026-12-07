using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Constants;
using ISynergy.Framework.Globalization.Abstractions.Services;
using Microsoft.Extensions.Logging;
using Moq;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.Mvvm.ViewModels.Tests;

[TestClass]
[RequiresUnreferencedCode("The view models use the default constructor, whose edit command clones items with reflection-based JSON serialization.")]
[RequiresDynamicCode("The view models use the default constructor, whose edit command clones items with reflection-based JSON serialization.")]
public class ViewModelSummaryTests
{
    private Mock<ICommonServices> _mockCommonServices;
    private Mock<ILogger> _mockLogger;
    private Mock<ILanguageService> _mockLanguageService;

    public ViewModelSummaryTests()
    {
        _mockCommonServices = new Mock<ICommonServices>();

        _mockLogger = new Mock<ILogger>();
        _mockLanguageService = new Mock<ILanguageService>();
        var mockMessengerService = new Mock<IMessengerService>();
        _mockCommonServices.SetupGet(s => s.MessengerService).Returns(mockMessengerService.Object);
    }

    public class TestEntity
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }

    public class TestSummaryViewModel : ViewModelSummary<TestEntity>
    {
        [RequiresUnreferencedCode("The view models use the default constructor, whose edit command clones items with reflection-based JSON serialization.")]
        [RequiresDynamicCode("The view models use the default constructor, whose edit command clones items with reflection-based JSON serialization.")]
        public TestSummaryViewModel(ICommonServices commonServices, ILogger<TestSummaryViewModel> logger)
            : base(commonServices, logger)
        {
        }

        public override Task AddAsync()
        {
            return Task.CompletedTask;
        }

        public override Task EditAsync(TestEntity e)
        {
            return Task.CompletedTask;
        }

        public override Task RemoveAsync(TestEntity e)
        {
            return Task.CompletedTask;
        }

        public override Task SearchAsync(object e)
        {
            return Task.CompletedTask;
        }
    }

    [TestMethod]
    public void Constructor_InitializesCollectionsAndCommands()
    {
        // Arrange & Act
        var viewModel = new TestSummaryViewModel(_mockCommonServices.Object, new Mock<ILogger<TestSummaryViewModel>>().Object);

        // Assert
        Assert.IsNotNull(viewModel.Items);
        Assert.IsNotNull(viewModel.AddCommand);
        Assert.IsNotNull(viewModel.EditCommand);
        Assert.IsNotNull(viewModel.DeleteCommand);
        Assert.IsNotNull(viewModel.RefreshCommand);
        Assert.IsNotNull(viewModel.SearchCommand);
        Assert.IsNotNull(viewModel.SubmitCommand);
    }

    [TestMethod]
    public async Task InitializeAsync_WithRefreshOnInitialization_RefreshesItems()
    {
        // Arrange
        var viewModel = new TestSummaryViewModel(_mockCommonServices.Object, new Mock<ILogger<TestSummaryViewModel>>().Object);
        viewModel.AutomaticValidationTrigger = true;

        // Act
        await viewModel.InitializeAsync();

        // Assert
        Assert.IsTrue(viewModel.IsInitialized);
    }

    public class RecordingSummaryViewModel : ViewModelSummary<TestEntity>
    {
        public RecordingSummaryViewModel(ICommonServices commonServices, ILogger<RecordingSummaryViewModel> logger, Func<TestEntity, TestEntity> cloneItem)
            : base(commonServices, logger, cloneItem)
        {
        }

        public TestEntity? Edited { get; private set; }

        public override Task AddAsync() => Task.CompletedTask;

        public override Task EditAsync(TestEntity e)
        {
            Edited = e;
            return Task.CompletedTask;
        }

        public override Task RemoveAsync(TestEntity e) => Task.CompletedTask;

        public override Task SearchAsync(object e) => Task.CompletedTask;
    }

    public class ReflectionSummaryViewModel : ViewModelSummary<TestEntity>
    {
        [RequiresUnreferencedCode("The view models use the default constructor, whose edit command clones items with reflection-based JSON serialization.")]
        [RequiresDynamicCode("The view models use the default constructor, whose edit command clones items with reflection-based JSON serialization.")]
        public ReflectionSummaryViewModel(ICommonServices commonServices, ILogger<ReflectionSummaryViewModel> logger)
            : base(commonServices, logger)
        {
        }

        public TestEntity? Edited { get; private set; }

        public override Task AddAsync() => Task.CompletedTask;

        public override Task EditAsync(TestEntity e)
        {
            Edited = e;
            return Task.CompletedTask;
        }

        public override Task RemoveAsync(TestEntity e) => Task.CompletedTask;

        public override Task SearchAsync(object e) => Task.CompletedTask;
    }

    private RecordingSummaryViewModel CreateRecording(Func<TestEntity, TestEntity>? cloneItem = null) =>
        new(_mockCommonServices.Object, new Mock<ILogger<RecordingSummaryViewModel>>().Object, cloneItem ?? (item => item));

    [TestMethod]
    public async Task EditCommand_CloneDelegate_EditsTheCloneOfTheItem()
    {
        var viewModel = CreateRecording(item => new TestEntity { Id = item.Id, Name = item.Name + " (copy)" });

        await viewModel.EditCommand.ExecuteAsync(new TestEntity { Id = 3, Name = "a" });

        Assert.IsNotNull(viewModel.Edited);
        Assert.AreEqual(3, viewModel.Edited.Id);
        Assert.AreEqual("a (copy)", viewModel.Edited.Name);
    }

    [TestMethod]
    public void Constructor_NullCloneDelegate_ThrowsArgumentNullException()
    {
        Assert.ThrowsExactly<ArgumentNullException>(() =>
            new RecordingSummaryViewModel(_mockCommonServices.Object, new Mock<ILogger<RecordingSummaryViewModel>>().Object, null!));
    }

    [TestMethod]
    public async Task EditCommand_DefaultConstructor_EditsAnIndependentCopy()
    {
        var viewModel = new ReflectionSummaryViewModel(_mockCommonServices.Object, new Mock<ILogger<ReflectionSummaryViewModel>>().Object);
        var original = new TestEntity { Id = 5, Name = "original", Description = "text" };

        await viewModel.EditCommand.ExecuteAsync(original);

        Assert.IsNotNull(viewModel.Edited);
        Assert.AreNotSame(original, viewModel.Edited);
        Assert.AreEqual(5, viewModel.Edited.Id);
        Assert.AreEqual("original", viewModel.Edited.Name);
        Assert.AreEqual("text", viewModel.Edited.Description);
    }

    [TestMethod]
    public void ApplyQueryAttributes_ParameterOfModelType_SetsSelectedItem()
    {
        var viewModel = CreateRecording();
        var entity = new TestEntity { Id = 1, Name = "selected" };

        viewModel.ApplyQueryAttributes(new Dictionary<string, object> { [GenericConstants.Parameter] = entity });

        Assert.AreSame(entity, viewModel.SelectedItem);
        Assert.IsTrue(viewModel.IsUpdate);
    }

    [TestMethod]
    public void ApplyQueryAttributes_ParameterOfOtherType_DoesNotSetSelectedItem()
    {
        var viewModel = CreateRecording();

        viewModel.ApplyQueryAttributes(new Dictionary<string, object> { [GenericConstants.Parameter] = "not an entity" });

        Assert.IsNull(viewModel.SelectedItem);
    }

    [TestMethod]
    public void ApplyQueryAttributes_WithoutParameter_DoesNotSetSelectedItem()
    {
        var viewModel = CreateRecording();

        viewModel.ApplyQueryAttributes(new Dictionary<string, object> { ["other"] = new TestEntity() });

        Assert.IsNull(viewModel.SelectedItem);
    }

    [TestMethod]
    public void SubmitCommand_CanExecute_RequiresAnItem()
    {
        var viewModel = CreateRecording();

        Assert.IsFalse(viewModel.SubmitCommand.CanExecute(null));
        Assert.IsTrue(viewModel.SubmitCommand.CanExecute(new TestEntity()));
    }

    [TestMethod]
    public async Task SubmitCommand_ValidItem_RaisesSubmittedWithThatItem()
    {
        var viewModel = CreateRecording();
        var entity = new TestEntity { Id = 9, Name = "submitted" };
        TestEntity? submitted = null;
        viewModel.Submitted += (_, e) => submitted = e.Result;

        await viewModel.SubmitCommand.ExecuteAsync(entity);

        Assert.AreSame(entity, submitted);
    }

    [TestMethod]
    public async Task SubmitCommand_InvalidViewModel_DoesNotRaiseSubmitted()
    {
        var viewModel = CreateRecording();
        viewModel.Validator = v => ((ViewModel)v).AddValidationError("Name", "Name is required.");
        var raised = false;
        viewModel.Submitted += (_, _) => raised = true;

        await viewModel.SubmitCommand.ExecuteAsync(new TestEntity());

        Assert.IsFalse(raised);
    }
}

