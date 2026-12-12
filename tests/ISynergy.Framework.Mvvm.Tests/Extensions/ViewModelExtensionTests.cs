using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions;
using ISynergy.Framework.Mvvm.Abstractions.ViewModels;
using ISynergy.Framework.Mvvm.ViewModels;
using Microsoft.Extensions.Logging;
using Moq;
using System.Diagnostics.CodeAnalysis;

namespace ISynergy.Framework.Mvvm.Extensions.Tests;

[TestClass]
public class ViewModelExtensionTests
{
    private Mock<ICommonServices> _mockCommonServices;

    public ViewModelExtensionTests()
    {
        _mockCommonServices = new Mock<ICommonServices>();
        var mockMessengerService = new Mock<IMessengerService>();
        _mockCommonServices.SetupGet(s => s.MessengerService).Returns(mockMessengerService.Object);
    }

    // Test classes
    public class TestView : IView
    {
        public required IViewModel ViewModel { get; set; }

        public bool IsEnabled { get; set; }

        public void Dispose()
        {
        }
    }

    public class TestWindow : IWindow
    {
        public required IViewModel ViewModel { get; set; }
        public bool IsEnabled { get; set; }

        public Task CloseAsync() =>
            throw new NotImplementedException();

        public void Dispose()
        {
        }
    }

    public class TestViewModel : ViewModel
    {
        public TestViewModel(ICommonServices commonServices, ILogger<TestViewModel> logger)
            : base(commonServices, logger)
        {
        }
    }

    public class GenericViewModel<T> : TestViewModel
    {
        public GenericViewModel(ICommonServices commonServices, ILogger<GenericViewModel<T>> logger)
            : base(commonServices, logger)
        {
        }
    }
    public interface ITestViewModel : IViewModel { }


    [TestMethod]
    [DataRow(typeof(ViewModels.MapsViewModel), "MapsViewModel")]
    [DataRow(typeof(ViewModels.NoteViewModel), "NoteViewModel")]
    public void GetNameOfViewModelByTypeTest(Type viewModelType, string expectedName)
    {
        string result = viewModelType.GetViewModelName();
        Assert.AreEqual(expectedName, result);
    }

    [TestMethod]
    public void GetViewModelName_WithGenericType_ReturnsBaseNameWithoutGenericNotation()
    {
        // Arrange
        var type = typeof(GenericViewModel<string>);

        // Act
        var result = type.GetViewModelName();

        // Assert
        Assert.AreEqual("GenericViewModel", result);
    }

    [TestMethod]
    [DataRow(typeof(ViewModels.MapsViewModel), "ISynergy.Framework.Mvvm.ViewModels.MapsViewModel")]
    [DataRow(typeof(ViewModels.NoteViewModel), "ISynergy.Framework.Mvvm.ViewModels.NoteViewModel")]
    public void GetFullNameOfViewModelByTypeTest(Type viewModelType, string expectedName)
    {
        string result = viewModelType.GetViewModelFullName();
        Assert.AreEqual(expectedName, result);
    }

    [TestMethod]
    public void GetViewModelFullName_WithGenericType_ReturnsFullNameWithoutGenericNotation()
    {
        // Arrange
        var type = typeof(GenericViewModel<string>);

        // Act
        var result = type.GetViewModelFullName();

        // Assert
        Assert.EndsWith("GenericViewModel", result);
        Assert.IsFalse(result.Contains('`'));
    }

    [TestMethod]
    public void GetViewModelName_FromInstance_ReturnsCorrectName()
    {
        // Arrange
        IViewModel viewModel = new TestViewModel(_mockCommonServices.Object, new Mock<ILogger<TestViewModel>>().Object);

        // Act
        var result = viewModel.GetViewModelName();

        // Assert
        Assert.AreEqual("TestViewModel", result);
    }

    [TestMethod]
    public void GetViewModelFullName_FromInstance_ReturnsCorrectFullName()
    {
        // Arrange
        IViewModel viewModel = new TestViewModel(_mockCommonServices.Object, new Mock<ILogger<TestViewModel>>().Object);

        // Act
        var result = viewModel.GetViewModelFullName();

        // Assert
        Assert.EndsWith("TestViewModel", result);
    }

    [TestMethod]
    public void GetRelatedView_FromViewModelType_ReturnsViewName()
    {
        // Arrange
        var viewModelType = typeof(TestViewModel);

        // Act
        var result = viewModelType.GetRelatedView();

        // Assert
        Assert.AreEqual("TestView", result);
    }

    [TestMethod]
    public void GetRelatedView_FromViewModelInstance_ReturnsViewName()
    {
        // Arrange
        IViewModel viewModel = new TestViewModel(_mockCommonServices.Object, new Mock<ILogger<TestViewModel>>().Object);

        // Act
        var result = viewModel.GetRelatedView();

        // Assert
        Assert.AreEqual("TestView", result);
    }

    [TestMethod]
    public void GetRelatedView_FromInterfaceType_RemovesIPrefix()
    {
        // Arrange
        var interfaceType = typeof(ITestViewModel);

        // Act
        var result = interfaceType.GetRelatedView();

        // Assert
        Assert.AreEqual("TestView", result);
    }

    [TestMethod]
    public void GetRelatedViewModel_FromViewType_ReturnsViewModelName()
    {
        // Arrange
        var viewType = typeof(TestView);

        // Act
        var result = viewType.GetRelatedViewModel();

        // Assert
        Assert.AreEqual("TestViewModel", result);
    }

    [TestMethod]
    public void GetRelatedViewModel_FromViewInstance_ReturnsViewModelName()
    {
        // Arrange
        var mockCommonServices = new Mock<ICommonServices>();
        var mockMessengerService = new Mock<IMessengerService>();
        mockCommonServices.SetupGet(s => s.MessengerService).Returns(mockMessengerService.Object);

        var view = new TestView
        {
            ViewModel = new TestViewModel(mockCommonServices.Object, new Mock<ILogger<TestViewModel>>().Object)
        };

        // Act
        var result = view.GetRelatedViewModel();

        // Assert
        Assert.AreEqual("TestViewModel", result);
    }

    [TestMethod]
    public void GetRelatedViewModel_FromWindowInstance_ReturnsViewModelName()
    {
        // Arrange
        var mockCommonServices = new Mock<ICommonServices>();
        var mockMessengerService = new Mock<IMessengerService>();
        mockCommonServices.SetupGet(s => s.MessengerService).Returns(mockMessengerService.Object);

        var window = new TestWindow
        {
            ViewModel = new TestViewModel(mockCommonServices.Object, new Mock<ILogger<TestViewModel>>().Object)
        };

        // Act
        var result = window.GetRelatedViewModel();

        // Assert
        Assert.AreEqual("TestViewModel", result);
    }

    [TestMethod]
    public void GetRelatedViewType_RegisteredType_ResolvesByFullAndShortName()
    {
        ViewModelExtensions.RegisterViewType(typeof(TestView));

        Assert.AreEqual(typeof(TestView), typeof(TestView).FullName!.GetRelatedViewType());
        Assert.AreEqual(typeof(TestView), "TestView".GetRelatedViewType());
    }

    [TestMethod]
    public void GetRelatedViewType_WithInvalidName_ReturnsNull()
    {
        // Arrange
        var nonExistentName = "NonExistent.Type.Name";

        // Act
        var result = nonExistentName.GetRelatedViewType();

        // Assert
        Assert.IsNull(result);
    }

    public class ScannedOnlyView
    {
    }

    // Assembly scanning is opt-in now; this is what the scanning registration relies on.
    [TestMethod]
    [RequiresUnreferencedCode("Reflection resolution is the subject of this test.")]
    public void GetRelatedViewType_AfterEnablingReflectionResolution_FindsUnregisteredTypes()
    {
        ViewModelExtensions.EnableReflectionViewResolution();

        Assert.AreEqual(typeof(ScannedOnlyView), nameof(ScannedOnlyView).GetRelatedViewType());
        Assert.AreEqual(typeof(ScannedOnlyView), typeof(ScannedOnlyView).FullName!.GetRelatedViewType());
    }
}
