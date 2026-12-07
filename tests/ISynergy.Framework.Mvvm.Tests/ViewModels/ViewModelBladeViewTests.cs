using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Base;
using ISynergy.Framework.Globalization.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using Microsoft.Extensions.Logging;
using Moq;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.Mvvm.ViewModels.Tests;

[TestClass]
[RequiresUnreferencedCode("The view models use the default constructor, whose edit command clones items with reflection-based JSON serialization.")]
[RequiresDynamicCode("The view models use the default constructor, whose edit command clones items with reflection-based JSON serialization.")]
public class ViewModelBladeViewTests
{
    private Mock<ICommonServices> _mockCommonServices;
    private Mock<ILanguageService> _mockLanguageService;

    public ViewModelBladeViewTests()
    {
        _mockCommonServices = new Mock<ICommonServices>();

        _mockLanguageService = new Mock<ILanguageService>();
        var mockMessengerService = new Mock<IMessengerService>();
        _mockCommonServices.SetupGet(s => s.MessengerService).Returns(mockMessengerService.Object);
    }

    public class TestBladeViewModel : ViewModelBladeView<TestEntity>
    {
        [RequiresUnreferencedCode("The view models use the default constructor, whose edit command clones items with reflection-based JSON serialization.")]
        [RequiresDynamicCode("The view models use the default constructor, whose edit command clones items with reflection-based JSON serialization.")]
        public TestBladeViewModel(ICommonServices commonServices, ILogger<TestBladeViewModel> logger)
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

        public override Task RetrieveItemsAsync(CancellationToken cancellationToken)
        {
            Items?.Add(new TestEntity { Id = 1, Name = "Test" });
            return Task.CompletedTask;
        }
    }

    public class TestObservableBladeViewViewModel : ViewModelBladeView<TestObservableEntity>
    {
        public int PropertyChangedCallCount { get; private set; }

        [RequiresUnreferencedCode("The view models use the default constructor, whose edit command clones items with reflection-based JSON serialization.")]
        [RequiresDynamicCode("The view models use the default constructor, whose edit command clones items with reflection-based JSON serialization.")]
        public TestObservableBladeViewViewModel(ICommonServices commonServices, ILogger<TestObservableBladeViewViewModel> logger)
  : base(commonServices, logger)
        {
            PropertyChanged += (s, e) =>
          {
              if (e.PropertyName == nameof(SelectedItem))
              {
                  PropertyChangedCallCount++;
              }
          };
        }

        public override Task AddAsync() => Task.CompletedTask;
        public override Task EditAsync(TestObservableEntity e) => Task.CompletedTask;
        public override Task RemoveAsync(TestObservableEntity e) => Task.CompletedTask;
        public override Task SearchAsync(object e) => Task.CompletedTask;
    }

    public class TestEntity
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }

    /// <summary>
    /// Observable entity for testing PropertyChanged subscription
    /// </summary>
    public class TestObservableEntity : ObservableClass
    {
        public string Name
        {
            get => GetValue<string>();
            set => SetValue(value);
        }

        public int Value
        {
            get => GetValue<int>();
            set => SetValue(value);
        }
    }

    [TestMethod]
    public void Constructor_InitializesCollectionsAndCommands()
    {
        // Arrange & Act
        var viewModel = new TestBladeViewModel(_mockCommonServices.Object, new Mock<ILogger<TestBladeViewModel>>().Object);

        // Assert
        Assert.IsNotNull(viewModel.Items);
        Assert.IsNotNull(viewModel.Blades);
        Assert.IsNotNull(viewModel.AddCommand);
        Assert.IsNotNull(viewModel.EditCommand);
        Assert.IsNotNull(viewModel.DeleteCommand);
        Assert.IsNotNull(viewModel.RefreshCommand);
        Assert.IsNotNull(viewModel.SearchCommand);
        Assert.IsNotNull(viewModel.SubmitCommand);
        Assert.IsFalse(viewModel.IsPaneVisible);
    }

    [TestMethod]
    public async Task Initialize_WithRefreshOnInitialization_CallsRefresh()
    {
        // Arrange
        var viewModel = new TestBladeViewModel(_mockCommonServices.Object, new Mock<ILogger<TestBladeViewModel>>().Object);

        // Act
        await viewModel.InitializeAsync();

        // Assert
        Assert.IsTrue(viewModel.IsInitialized);
    }

    [TestMethod]
    public void SetSelectedItem_UpdatesPropertyAndFlag()
    {
        // Arrange
        var viewModel = new TestBladeViewModel(_mockCommonServices.Object, new Mock<ILogger<TestBladeViewModel>>().Object);
        var entity = new TestEntity { Id = 1, Description = "Test" };

        // Act
        viewModel.SetSelectedItem(entity);

        // Assert
        Assert.AreEqual(entity, viewModel.SelectedItem);
        Assert.IsTrue(viewModel.IsUpdate);
    }

    [TestMethod]
    public void Cleanup_ClearsCollectionsAndCommands()
    {
        // Arrange
        var viewModel = new TestBladeViewModel(_mockCommonServices.Object, new Mock<ILogger<TestBladeViewModel>>().Object);
        viewModel.Items?.Add(new TestEntity());

        // Act
        viewModel.Cleanup();
        Assert.IsNull(viewModel.Items);

        viewModel.Dispose();
        Assert.IsTrue(viewModel.IsDisposed);
    }

    [TestMethod]
    public async Task RetrieveItemsAsync_PopulatesItems()
    {
        // Arrange
        var viewModel = new TestBladeViewModel(_mockCommonServices.Object, new Mock<ILogger<TestBladeViewModel>>().Object);

        // Act
        await viewModel.RetrieveItemsAsync(CancellationToken.None);

        // Assert
        Assert.AreEqual(1, viewModel.Items?.Count);
    }

    #region PropertyChanged Subscription Tests

    [TestMethod]
    public void SelectedItem_WhenSetWithObservableEntity_SubscribesToPropertyChanged()
    {
        // Arrange
        var viewModel = new TestObservableBladeViewViewModel(_mockCommonServices.Object, new Mock<ILogger<TestObservableBladeViewViewModel>>().Object);
        var entity = new TestObservableEntity { Name = "Initial", Value = 10 };

        // Act
        viewModel.SetSelectedItem(entity);
        var initialCount = viewModel.PropertyChangedCallCount;

        // Change a property on the entity
        entity.Name = "Changed";

        // Assert
        Assert.IsGreaterThan(initialCount, viewModel.PropertyChangedCallCount,
     "PropertyChanged should be raised when nested property changes");
    }

    [TestMethod]
    public void SelectedItem_WhenNestedPropertyChanges_RaisesPropertyChangedForSelectedItem()
    {
        // Arrange
        var viewModel = new TestObservableBladeViewViewModel(_mockCommonServices.Object, new Mock<ILogger<TestObservableBladeViewViewModel>>().Object);
        var entity = new TestObservableEntity { Name = "Test", Value = 5 };
        viewModel.SetSelectedItem(entity);

        var propertyChangedRaised = false;
        viewModel.PropertyChanged += (s, e) =>
      {
          if (e.PropertyName == nameof(viewModel.SelectedItem))
              propertyChangedRaised = true;
      };

        // Act - Change nested property
        entity.Value = 20;

        // Assert
        Assert.IsTrue(propertyChangedRaised,
            "SelectedItem PropertyChanged should be raised when nested property changes");
    }

    [TestMethod]
    public void SelectedItem_WhenReplacedWithNewObservableEntity_UnsubscribesFromOld()
    {
        // Arrange
        var viewModel = new TestObservableBladeViewViewModel(_mockCommonServices.Object, new Mock<ILogger<TestObservableBladeViewViewModel>>().Object);
        var firstEntity = new TestObservableEntity { Name = "First" };
        var secondEntity = new TestObservableEntity { Name = "Second" };

        // Set first entity and establish baseline
        viewModel.SetSelectedItem(firstEntity);
        var baselineCount = viewModel.PropertyChangedCallCount;

        // Act - Replace with second entity (this will increment count once)
        viewModel.SetSelectedItem(secondEntity);
        var countAfterReplacement = viewModel.PropertyChangedCallCount;

        // Change the FIRST entity (should NOT trigger PropertyChanged)
        firstEntity.Name = "Changed";
        var countAfterFirstChange = viewModel.PropertyChangedCallCount;

        // Change the SECOND entity (should trigger PropertyChanged)
        secondEntity.Name = "Changed";
        var countAfterSecondChange = viewModel.PropertyChangedCallCount;

        // Assert
        Assert.AreEqual(countAfterReplacement, countAfterFirstChange,
     "Changing old entity should not raise PropertyChanged after replacement");
        Assert.IsGreaterThan(countAfterFirstChange, countAfterSecondChange,
    "Changing new entity should raise PropertyChanged");
        Assert.AreEqual(baselineCount + 1, countAfterReplacement,
           "Replacing SelectedItem should raise PropertyChanged once");
    }

    [TestMethod]
    public void SubmitCommand_WhenObservableEntityPropertyChanges_NotifyCanExecuteChangedIsCalled()
    {
        // Arrange
        var viewModel = new TestObservableBladeViewViewModel(_mockCommonServices.Object, new Mock<ILogger<TestObservableBladeViewViewModel>>().Object);
        var entity = new TestObservableEntity { Name = "Test", Value = 10 };
        viewModel.SetSelectedItem(entity);

        var canExecuteChangedRaised = false;
        viewModel.SubmitCommand.CanExecuteChanged += (s, e) => canExecuteChangedRaised = true;

        // Act
        entity.Value = 20;

        // Assert
        Assert.IsTrue(canExecuteChangedRaised,
            "CanExecuteChanged should be raised when nested observable property changes");
    }

    #endregion

    #region Cleanup and Disposal Tests

    [TestMethod]
    public void Cleanup_WithObservableEntity_UnsubscribesFromPropertyChanged()
    {
        // Arrange
        var viewModel = new TestObservableBladeViewViewModel(_mockCommonServices.Object, new Mock<ILogger<TestObservableBladeViewViewModel>>().Object);
        var entity = new TestObservableEntity { Name = "Test" };
        viewModel.SetSelectedItem(entity);
        var countBeforeCleanup = viewModel.PropertyChangedCallCount;

        // Act
        viewModel.Cleanup();

        // Change entity after cleanup
        entity.Name = "Changed";
        var countAfterCleanup = viewModel.PropertyChangedCallCount;

        // Assert
        Assert.AreEqual(countBeforeCleanup, countAfterCleanup,
      "PropertyChanged should not be raised after cleanup");
        Assert.IsNull(viewModel.SelectedItem);
    }

    [TestMethod]
    public void Dispose_WithObservableEntity_UnsubscribesFromPropertyChanged()
    {
        // Arrange
        var viewModel = new TestObservableBladeViewViewModel(_mockCommonServices.Object, new Mock<ILogger<TestObservableBladeViewViewModel>>().Object);
        var entity = new TestObservableEntity { Name = "Test" };
        viewModel.SetSelectedItem(entity);
        var countBeforeDispose = viewModel.PropertyChangedCallCount;

        // Act
        viewModel.Dispose();

        // Change entity after disposal
        entity.Name = "Changed";
        var countAfterDispose = viewModel.PropertyChangedCallCount;

        // Assert
        Assert.AreEqual(countBeforeDispose, countAfterDispose,
        "PropertyChanged should not be raised after disposal");
    }

    #endregion

    public class JsonContextBladeViewModel : ViewModelBladeView<CloneItem>
    {
        public JsonContextBladeViewModel(ICommonServices commonServices, ILogger<JsonContextBladeViewModel> logger)
            : base(commonServices, logger, CloneItemJsonContext.Default)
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

    private TestBladeViewModel CreateBlade() =>
        new(_mockCommonServices.Object, new Mock<ILogger<TestBladeViewModel>>().Object);

    [TestMethod]
    public void Owner_Set_ReturnsOwnerAndRaisesPropertyChanged()
    {
        var viewModel = CreateBlade();
        var owner = new Mock<IViewModelBladeView>().Object;
        var raised = new List<string?>();
        viewModel.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        viewModel.Owner = owner;

        Assert.AreSame(owner, viewModel.Owner);
        Assert.Contains(nameof(viewModel.Owner), raised);
    }

    [TestMethod]
    public void IsDisabled_Set_ReturnsValueAndRaisesPropertyChanged()
    {
        var viewModel = CreateBlade();
        var raised = new List<string?>();
        viewModel.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        Assert.IsFalse(viewModel.IsDisabled);
        viewModel.IsDisabled = true;

        Assert.IsTrue(viewModel.IsDisabled);
        Assert.Contains(nameof(viewModel.IsDisabled), raised);
    }

    [TestMethod]
    public void IsPaneVisible_Set_ReturnsValueAndRaisesPropertyChanged()
    {
        var viewModel = CreateBlade();
        var raised = new List<string?>();
        viewModel.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        viewModel.IsPaneVisible = true;

        Assert.IsTrue(viewModel.IsPaneVisible);
        Assert.Contains(nameof(viewModel.IsPaneVisible), raised);
    }

    [TestMethod]
    public void SubmitCommand_CanExecute_UsesParameterOrFallsBackToSelectedItem()
    {
        var viewModel = CreateBlade();

        Assert.IsFalse(viewModel.SubmitCommand.CanExecute(null));
        Assert.IsTrue(viewModel.SubmitCommand.CanExecute(new TestEntity()));

        viewModel.SetSelectedItem(new TestEntity { Id = 1 });

        Assert.IsTrue(viewModel.SubmitCommand.CanExecute(null));
    }

    [TestMethod]
    public async Task SubmitCommand_WithoutParameter_SubmitsTheSelectedItem()
    {
        var viewModel = CreateBlade();
        var selected = new TestEntity { Id = 4, Name = "selected" };
        viewModel.SetSelectedItem(selected);
        TestEntity? submitted = null;
        viewModel.Submitted += (_, e) => submitted = e.Result;

        await viewModel.SubmitCommand.ExecuteAsync(null);

        Assert.AreSame(selected, submitted);
    }

    [TestMethod]
    public async Task SubmitCommand_WithParameter_SubmitsTheParameterInsteadOfTheSelection()
    {
        var viewModel = CreateBlade();
        viewModel.SetSelectedItem(new TestEntity { Id = 1 });
        var other = new TestEntity { Id = 2 };
        TestEntity? submitted = null;
        viewModel.Submitted += (_, e) => submitted = e.Result;

        await viewModel.SubmitCommand.ExecuteAsync(other);

        Assert.AreSame(other, submitted);
    }

    [TestMethod]
    public async Task EditCommand_JsonContextConstructor_EditsAnIndependentCopy()
    {
        var viewModel = new JsonContextBladeViewModel(_mockCommonServices.Object, new Mock<ILogger<JsonContextBladeViewModel>>().Object);
        var original = new CloneItem { Name = "blade" };

        await viewModel.EditCommand.ExecuteAsync(original);

        Assert.IsNotNull(viewModel.Edited);
        Assert.AreNotSame(original, viewModel.Edited);
        Assert.AreEqual("blade", viewModel.Edited.Name);
        Assert.IsNotNull(viewModel.Blades);
    }
}

