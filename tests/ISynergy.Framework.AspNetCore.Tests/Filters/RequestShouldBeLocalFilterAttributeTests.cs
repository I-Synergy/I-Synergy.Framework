using System.Net;
using ISynergy.Framework.AspNetCore.Filters;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.AspNetCore.Tests.Filters;

[TestClass]
public class RequestShouldBeLocalFilterAttributeTests
{
    private static ActionExecutingContext Execute(DefaultHttpContext httpContext)
    {
        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var context = new ActionExecutingContext(actionContext, new List<IFilterMetadata>(), new Dictionary<string, object?>(), controller: null!);
        new RequestShouldBeLocalFilterAttribute().OnActionExecuting(context);
        return context;
    }

    [TestMethod]
    public void OnActionExecuting_LocalRequest_DoesNotSetResult()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Connection.RemoteIpAddress = IPAddress.Loopback;
        httpContext.Connection.LocalIpAddress = IPAddress.Loopback;

        var context = Execute(httpContext);

        Assert.IsNull(context.Result);
    }

    [TestMethod]
    public void OnActionExecuting_RemoteRequest_ReturnsForbid()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Connection.RemoteIpAddress = IPAddress.Parse("203.0.113.7");
        httpContext.Connection.LocalIpAddress = IPAddress.Parse("10.0.0.5");

        var context = Execute(httpContext);

        Assert.IsInstanceOfType<ForbidResult>(context.Result);
    }

    [TestMethod]
    public void OnActionExecuting_RelayedByProxyOnSameHost_ReturnsForbid()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Connection.RemoteIpAddress = IPAddress.Loopback;
        httpContext.Connection.LocalIpAddress = IPAddress.Loopback;
        httpContext.Request.Headers["X-Forwarded-For"] = "203.0.113.7";

        var context = Execute(httpContext);

        Assert.IsInstanceOfType<ForbidResult>(context.Result);
    }
}
