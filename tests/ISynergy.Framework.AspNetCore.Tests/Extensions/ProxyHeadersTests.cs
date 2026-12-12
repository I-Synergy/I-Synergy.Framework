using ISynergy.Framework.AspNetCore.Extensions;
using Microsoft.AspNetCore.Http;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Net;

namespace ISynergy.Framework.AspNetCore.Tests.Extensions;

[TestClass]
public class ProxyHeadersTests
{
    private static readonly string[] ExpectedCustomValues = ["kept"];

    [TestMethod]
    public void CreateProxyHttpRequest_HopByHopHeaders_AreNotForwarded()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Get;
        context.Request.Headers.Connection = "keep-alive";
        context.Request.Headers.KeepAlive = "timeout=5";
        context.Request.Headers.Upgrade = "h2c";
        context.Request.Headers.ProxyAuthorization = "Basic abc";
        context.Request.Headers.TE = "trailers";
        context.Request.Headers["X-Custom"] = "kept";

        var request = context.CreateProxyHttpRequest(new Uri("http://backend.local/resource"));

        Assert.IsFalse(request.Headers.Contains("Connection"));
        Assert.IsFalse(request.Headers.Contains("Keep-Alive"));
        Assert.IsFalse(request.Headers.Contains("Upgrade"));
        Assert.IsFalse(request.Headers.Contains("Proxy-Authorization"));
        Assert.IsFalse(request.Headers.Contains("TE"));
        Assert.AreSequenceEqual(ExpectedCustomValues, request.Headers.GetValues("X-Custom").ToArray());
    }

    [TestMethod]
    public async Task SendProxiedHttpRequestAsync_HopByHopResponseHeaders_AreNotCopied()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("body")
        };
        response.Headers.TryAddWithoutValidation("Connection", "close");
        response.Headers.TryAddWithoutValidation("Keep-Alive", "timeout=5");
        response.Headers.TryAddWithoutValidation("X-Custom", "kept");

        await context.SendProxiedHttpRequestAsync(response);

        Assert.IsFalse(context.Response.Headers.ContainsKey("Connection"));
        Assert.IsFalse(context.Response.Headers.ContainsKey("Keep-Alive"));
        Assert.AreEqual("kept", context.Response.Headers["X-Custom"].ToString());
    }
}
