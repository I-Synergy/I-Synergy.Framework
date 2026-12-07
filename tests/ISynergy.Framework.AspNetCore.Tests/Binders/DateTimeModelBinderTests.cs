using ISynergy.Framework.AspNetCore.Binders;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;

namespace ISynergy.Framework.AspNetCore.Tests.Binders;

[TestClass]
public class DateTimeModelBinderTests
{
    [TestMethod]
    public async Task BindModelAsync_ValidValue_BindsTheDate()
    {
        var context = CreateContext("2026-03-01T10:00:00");

        await new DateTimeModelBinder(DateTimeKind.Unspecified).BindModelAsync(context.Object);

        Assert.IsTrue(context.Object.Result.IsModelSet);
        Assert.AreEqual(new DateTime(2026, 3, 1, 10, 0, 0), context.Object.Result.Model);
    }

    [TestMethod]
    public async Task BindModelAsync_UnparsableValue_ReportsAModelError()
    {
        var context = CreateContext("not a date");

        await new DateTimeModelBinder(DateTimeKind.Utc).BindModelAsync(context.Object);

        Assert.IsFalse(context.Object.Result.IsModelSet);
        Assert.AreEqual(1, context.Object.ModelState.ErrorCount);
    }

    [TestMethod]
    public async Task BindModelAsync_EmptyValue_LeavesTheModelUnsetWithoutError()
    {
        var context = CreateContext("  ");

        await new DateTimeModelBinder(DateTimeKind.Utc).BindModelAsync(context.Object);

        Assert.IsFalse(context.Object.Result.IsModelSet);
        Assert.AreEqual(0, context.Object.ModelState.ErrorCount);
    }

    private static Mock<ModelBindingContext> CreateContext(string value)
    {
        var valueProvider = new Mock<IValueProvider>();
        valueProvider.Setup(x => x.GetValue("date")).Returns(new ValueProviderResult(value));

        var context = new Mock<ModelBindingContext>();
        context.SetupGet(x => x.ModelType).Returns(typeof(DateTime));
        context.SetupGet(x => x.ModelName).Returns("date");
        context.SetupGet(x => x.ValueProvider).Returns(valueProvider.Object);
        context.SetupGet(x => x.ModelState).Returns(new ModelStateDictionary());
        context.SetupProperty(x => x.Result);

        return context;
    }
}
