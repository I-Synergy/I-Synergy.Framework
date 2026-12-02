using ISynergy.Framework.AspNetCore.Handlers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Text.Json;

namespace ISynergy.Framework.AspNetCore.Tests.Handlers;

[TestClass]
public class GlobalExceptionHandlerTest
{
    private sealed class FakeProblemDetailsFactory : ProblemDetailsFactory
    {
        public override ProblemDetails CreateProblemDetails(HttpContext httpContext, int? statusCode = null, string? title = null, string? type = null, string? detail = null, string? instance = null) =>
            new() { Status = statusCode, Title = title, Type = type, Detail = detail, Instance = instance };

        public override ValidationProblemDetails CreateValidationProblemDetails(HttpContext httpContext, Microsoft.AspNetCore.Mvc.ModelBinding.ModelStateDictionary modelStateDictionary, int? statusCode = null, string? title = null, string? type = null, string? detail = null, string? instance = null) =>
            new(modelStateDictionary) { Status = statusCode };
    }

    [TestMethod]
    public async Task TryHandleAsync_UnhandledException_WritesProblemJson500()
    {
        var context = new DefaultHttpContext { TraceIdentifier = "trace-1" };
        context.Response.Body = new MemoryStream();
        var handler = new GlobalExceptionHandler(NullLogger<GlobalExceptionHandler>.Instance, new FakeProblemDetailsFactory());

        var handled = await handler.TryHandleAsync(context, new InvalidOperationException("secret"), CancellationToken.None);

        Assert.IsTrue(handled);
        Assert.AreEqual(500, context.Response.StatusCode);
        StringAssert.StartsWith(context.Response.ContentType, "application/problem+json");

        context.Response.Body.Position = 0;
        using var doc = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.AreEqual(500, doc.RootElement.GetProperty("status").GetInt32());
        var detail = doc.RootElement.GetProperty("detail").GetString()!;
        StringAssert.Contains(detail, "trace-1");
        Assert.IsFalse(detail.Contains("secret"));
    }
}
