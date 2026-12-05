using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Attributes;

namespace ISynergy.Framework.Core.Base;

/// <summary>
/// Nested validation through <see cref="ObservableValidatedClass.Validate(bool)"/>.
/// </summary>
[TestClass]
public class ObservableNestedValidationTests
{
    private class Child : ObservableValidatedClass
    {
        public Child()
        {
            Validator = new Action<IObservableValidatedClass>(_ =>
            {
                if (string.IsNullOrEmpty(Name))
                    AddValidationError(nameof(Name), "Name is required.");
            });
        }

        public string? Name
        {
            get => GetValue<string?>();
            set => SetValue(value);
        }
    }

    private class Parent : ObservableValidatedClass
    {
        public Child? Required { get; set; }

        [IgnoreValidation]
        public Child? Ignored { get; set; }
    }

    [TestMethod]
    public void Validate_NestedChildIsInvalid_ParentIsInvalidWithChildError()
    {
        var parent = new Parent { Required = new Child() };

        var result = parent.Validate();

        Assert.IsFalse(result);
        Assert.IsNotNull(parent.Errors);
        Assert.IsTrue(parent.Errors.Any(e => e.Key == nameof(Child.Name)));
    }

    [TestMethod]
    public void Validate_NestedChildIsValid_ParentIsValid()
    {
        var parent = new Parent { Required = new Child { Name = "ok" } };

        Assert.IsTrue(parent.Validate());
        Assert.AreEqual(0, parent.Errors?.Count);
    }

    [TestMethod]
    public void Validate_IgnoredNestedChild_IsNotValidated()
    {
        var parent = new Parent { Required = new Child { Name = "ok" }, Ignored = new Child() };

        Assert.IsTrue(parent.Validate());
    }

    [TestMethod]
    public void Validate_WithoutUnderlyingProperties_DoesNotValidateNestedChild()
    {
        var parent = new Parent { Required = new Child() };

        Assert.IsTrue(parent.Validate(validateUnderlayingProperties: false));
    }

    [TestMethod]
    public void Validate_NullNestedChild_IsValid()
    {
        var parent = new Parent { Required = null };

        Assert.IsTrue(parent.Validate());
    }
}
