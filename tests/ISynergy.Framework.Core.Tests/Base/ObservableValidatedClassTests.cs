using ISynergy.Framework.Core.Fixtures;

namespace ISynergy.Framework.Core.Base;

[TestClass]
public class ObservableValidatedClassTests
{
    private static readonly string[] ExpectedNameErrors = ["first", "second"];
    private static readonly string[] ExpectedAllErrors = ["ab", "c"];

    [TestMethod]
    public void Dispose_ShouldMarkObjectAsDisposed()
    {
        // Arrange
        var observable = new TestObservableClass();

        // Act
        observable.Dispose();

        // Assert
        Assert.IsTrue(observable.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => observable.EnsureNotDisposed());
    }

    [TestMethod]
    public void Dispose_ShouldClearProperties()
    {
        // Arrange
        var observable = new TestObservableClass();
        observable.TestProperty = "test";

        // Act
        observable.Dispose();

        // Assert
        Assert.IsEmpty(observable.Properties);
    }

    [TestMethod]
    public void Dispose_ShouldClearErrors()
    {
        // Arrange
        var observable = new TestObservableClass();
        observable.AddValidationError("TestProperty", "Error");

        // Act
        observable.Dispose();

        // Assert
        Assert.IsNull(observable.Errors);
    }

    [TestMethod]
    public void Dispose_MultipleCallsShouldBeHandledGracefully()
    {
        // Arrange
        var observable = new TestObservableClass();

        // Act & Assert - should not throw
        Exception? observed = null;
        try
        {
            observable.Dispose();
            observable.Dispose();
        }
        catch (Exception ex) { observed = ex; }

        Assert.IsNull(observed);
    }

    [TestMethod]
    public async Task DisposeAsync_ShouldMarkObjectAsDisposed()
    {
        // Arrange
        var observable = new TestObservableClass();

        // Act
        await observable.DisposeAsync();

        // Assert
        Assert.IsTrue(observable.IsAsyncDisposed);
        Assert.Throws<ObjectDisposedException>(() => observable.EnsureNotDisposed());
    }

    [TestMethod]
    public async Task DisposeAsync_ShouldHandleAsyncDisposableProperties()
    {
        // Arrange
        var observable = new TestObservableClass();
        var asyncProperty = new AsyncDisposableProperty("TestProperty");
        observable.Properties.TryAdd("TestProperty", asyncProperty);

        // Act
        await observable.DisposeAsync();

        // Assert
        Assert.IsTrue(asyncProperty.IsAsyncDisposed);
        Assert.IsEmpty(observable.Properties);
    }

    [TestMethod]
    public async Task DisposeAsync_MultipleCallsShouldBeHandledGracefully()
    {
        // Arrange
        var observable = new TestObservableClass();

        // Act & Assert - should not throw
        await observable.DisposeAsync();
        await observable.DisposeAsync();

        Assert.IsTrue(observable.IsDisposed);
    }

    [TestMethod]
    public void PropertyAccess_ShouldThrowAfterDisposal()
    {
        // Arrange
        var observable = new TestObservableClass();
        observable.TestProperty = "test";

        // Act
        observable.Dispose();

        // Assert
        Assert.Throws<ObjectDisposedException>(() => observable.TestProperty = "new value");
    }

    [TestMethod]
    public void Events_ShouldBeUnsubscribedAfterDisposal()
    {
        // Arrange
        var observable = new TestObservableClass();
        var propertyChangedFired = false;
        observable.PropertyChanged += (s, e) => propertyChangedFired = true;

        // Act
        observable.Dispose();

        // Try to trigger property changed after disposal
        try
        {
            observable.TestProperty = "new value";
        }
        catch (ObjectDisposedException)
        {
            // Expected
        }

        // Assert
        Assert.IsFalse(propertyChangedFired);
    }

    [TestMethod]
    public async Task MixedDisposal_ShouldHandleBothSyncAndAsyncDisposal()
    {
        // Arrange
        var observable = new TestObservableClass();
        var asyncProperty = new AsyncDisposableProperty("TestProperty");
        observable.Properties.TryAdd("TestProperty", asyncProperty);

        // Act - Test both disposal methods
        observable.Dispose();
        await observable.DisposeAsync();

        // Assert
        Assert.IsTrue(observable.IsDisposed);
        Assert.IsTrue(observable.IsAsyncDisposed);
        Assert.IsEmpty(observable.Properties);
    }

    private sealed class ValidatingModel : ObservableValidatedClass
    {
        public int ValidatorCalls { get; private set; }

        public ValidatingModel(bool automaticValidationTrigger)
            : base(automaticValidationTrigger)
        {
            Validator = _ =>
            {
                ValidatorCalls++;

                if (string.IsNullOrEmpty(Name))
                    AddValidationError(nameof(Name), "Name is required.");
            };
        }

        public string? Name
        {
            get => GetValue<string?>();
            set => SetValue(value);
        }
    }

    [TestMethod]
    public void Revert_AutomaticValidationTrigger_ValidatesAfterwards()
    {
        using var model = new ValidatingModel(automaticValidationTrigger: true);
        model.Name = "valid";
        var before = model.ValidatorCalls;

        model.Revert();

        Assert.AreEqual(before + 1, model.ValidatorCalls);
    }

    [TestMethod]
    public void Revert_WithoutAutomaticValidationTrigger_DoesNotValidate()
    {
        using var model = new ValidatingModel(automaticValidationTrigger: false);
        model.Name = "valid";

        model.Revert();

        Assert.AreEqual(0, model.ValidatorCalls);
    }

    [TestMethod]
    public void MarkAsClean_AutomaticValidationTrigger_ValidatesAndReportsErrors()
    {
        using var model = new ValidatingModel(automaticValidationTrigger: true);

        model.MarkAsClean();

        Assert.AreEqual(1, model.ValidatorCalls);
        Assert.IsFalse(model.IsValid);
        Assert.IsTrue(model.HasError(nameof(ValidatingModel.Name)));
    }

    [TestMethod]
    public void MarkAsClean_WithoutAutomaticValidationTrigger_DoesNotValidate()
    {
        using var model = new ValidatingModel(automaticValidationTrigger: false);

        model.MarkAsClean();

        Assert.AreEqual(0, model.ValidatorCalls);
        Assert.IsTrue(model.IsValid);
    }

    [TestMethod]
    public void Error_WithValidationErrors_ReturnsEmptyString()
    {
        using var model = new ValidatingModel(automaticValidationTrigger: false);
        model.AddValidationError("Name", "Name is required.");

        Assert.AreEqual(string.Empty, model.Error);
    }

    [TestMethod]
    public void Indexer_PropertyWithError_ReturnsErrorMessage()
    {
        using var model = new ValidatingModel(automaticValidationTrigger: false);
        model.AddValidationError("Name", "Name is required.");

        Assert.AreEqual("Name is required.", model["Name"]);
    }

    [TestMethod]
    public void Indexer_PropertyWithoutErrorOrEmptyName_ReturnsEmptyString()
    {
        using var model = new ValidatingModel(automaticValidationTrigger: false);
        model.AddValidationError("Name", "Name is required.");

        Assert.AreEqual(string.Empty, model["Other"]);
        Assert.AreEqual(string.Empty, model[string.Empty]);
    }

    [TestMethod]
    public void GetErrors_ForProperty_ReturnsOnlyThatPropertysMessages()
    {
        using var model = new ValidatingModel(automaticValidationTrigger: false);
        model.AddValidationError("Name", "first");
        model.AddValidationError("Name", "second");
        model.AddValidationError("Other", "third");

        var errors = model.GetErrors("Name").Cast<string>().ToList();

        Assert.AreSequenceEqual(ExpectedNameErrors, errors);
    }

    [TestMethod]
    public void GetErrors_UnknownProperty_ReturnsNoMessages()
    {
        using var model = new ValidatingModel(automaticValidationTrigger: false);
        model.AddValidationError("Name", "first");

        Assert.IsEmpty(model.GetErrors("Unknown").Cast<string>());
    }

    [TestMethod]
    public void GetErrors_NullOrEmptyProperty_ReturnsEveryMessage()
    {
        using var model = new ValidatingModel(automaticValidationTrigger: false);
        model.AddValidationError("Name", "ab");
        model.AddValidationError("Other", "c");

        var all = model.GetErrors(null).Cast<string>().ToList();

        Assert.AreSequenceEqual(ExpectedAllErrors, all, SequenceOrder.InAnyOrder);
    }

    [TestMethod]
    public void GetErrors_AfterDispose_ReturnsNoMessages()
    {
        var model = new ValidatingModel(automaticValidationTrigger: false);
        model.AddValidationError("Name", "first");
        model.Dispose();

        Assert.IsEmpty(model.GetErrors("Name").Cast<object>());
        Assert.IsEmpty(model.GetErrors(null).Cast<object>());
        Assert.AreEqual(string.Empty, model["Name"]);
    }
}
