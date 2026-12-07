using ISynergy.Framework.AspNetCore.Filters;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.AspNetCore.Tests.Filters;

[TestClass]
public class NoNullModelsFilterAttributeTests
{
    [TestMethod]
    public void OnActionExecuting_NullRequiredArgument_AddsRequiredModelError()
    {
        var context = CreateContext(new Dictionary<string, object?> { ["model"] = null }, []);

        new NoNullModelsFilterAttribute().OnActionExecuting(context);

        Assert.IsFalse(context.ModelState.IsValid);
        Assert.AreEqual("The model field is required.", context.ModelState["model"]!.Errors[0].ErrorMessage);
    }

    [TestMethod]
    public void OnActionExecuting_NullOptionalArgument_DoesNotAddModelError()
    {
        var optional = new ControllerParameterDescriptor
        {
            Name = "model",
            ParameterInfo = typeof(NoNullModelsFilterAttributeTests).GetMethod(nameof(OptionalParameterTarget))!.GetParameters()[0]
        };
        var context = CreateContext(new Dictionary<string, object?> { ["model"] = null }, [optional]);

        new NoNullModelsFilterAttribute().OnActionExecuting(context);

        Assert.IsTrue(context.ModelState.IsValid);
    }

    [TestMethod]
    public void OnActionExecuting_NoNullArguments_LeavesModelStateValid()
    {
        var context = CreateContext(new Dictionary<string, object?> { ["model"] = "value" }, []);

        new NoNullModelsFilterAttribute().OnActionExecuting(context);

        Assert.IsTrue(context.ModelState.IsValid);
    }

    public static void OptionalParameterTarget(string? model = null)
    {
    }

    private static ActionExecutingContext CreateContext(IDictionary<string, object?> arguments, IList<ParameterDescriptor> parameters)
    {
        var actionDescriptor = new ActionDescriptor { Parameters = parameters };
        var actionContext = new ActionContext(new DefaultHttpContext(), new RouteData(), actionDescriptor);
        return new ActionExecutingContext(actionContext, [], arguments, new object());
    }
}
