using ISynergy.Framework.AspNetCore.Extensions;
using Microsoft.AspNetCore.Http;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.AspNetCore.Tests.Extensions;

[TestClass]
public class HttpRequestExtensionsTests
{
    [TestMethod]
    public void CreateProxyHttpRequest_GetWithHeaders_CopiesHeadersAndTargetsUri()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Get;
        context.Request.Headers["X-Trace"] = "abc";
        var uri = new Uri("https://backend.example.com/api/items?page=1");

        var result = context.CreateProxyHttpRequest(uri);

        Assert.AreEqual(uri, result.RequestUri);
        Assert.AreEqual(HttpMethod.Get, result.Method);
        Assert.AreEqual("backend.example.com", result.Headers.Host);
        Assert.Contains("abc", result.Headers.GetValues("X-Trace").ToList());
        Assert.IsNull(result.Content);
    }

    [TestMethod]
    public void CreateProxyHttpRequest_PostWithBody_StreamsRequestBodyAsContent()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.Body = new MemoryStream();

        var result = context.CreateProxyHttpRequest(new Uri("https://backend.example.com/api/items"));

        Assert.AreEqual(HttpMethod.Post, result.Method);
        Assert.IsNotNull(result.Content);
    }

    [TestMethod]
    public void CreateProxyHttpRequest_PostWithContentTypeHeader_ForwardsContentType()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Post;
        context.Request.Body = new MemoryStream();
        context.Request.Headers["Content-Type"] = "application/json";

        var result = context.CreateProxyHttpRequest(new Uri("https://backend.example.com/api/items"));

        var forwarded = result.Content?.Headers.ContentType?.MediaType
            ?? result.Headers.GetValues("Content-Type").FirstOrDefault();
        Assert.AreEqual("application/json", forwarded);
    }
}
