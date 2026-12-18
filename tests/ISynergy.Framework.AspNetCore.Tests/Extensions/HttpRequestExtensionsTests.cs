using ISynergy.Framework.AspNetCore.Extensions;
using Microsoft.AspNetCore.Http;
using System.Net;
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
        context.Request.ContentType = "application/json";

        var result = context.CreateProxyHttpRequest(new Uri("https://backend.example.com/api/items"));

        var forwarded = result.Content?.Headers.ContentType?.MediaType
            ?? result.Headers.GetValues("Content-Type").FirstOrDefault();
        Assert.AreEqual("application/json", forwarded);
    }

    [TestMethod]
    public void CreateProxyHttpRequest_CredentialHeaders_AreStrippedByDefault()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Get;
        context.Request.Headers.Authorization = "Bearer secret";
        context.Request.Headers.Cookie = "session=secret";
        context.Request.Headers["X-Api-Key"] = "secret";
        context.Request.Headers["X-Trace"] = "abc";

        var result = context.CreateProxyHttpRequest(new Uri("https://backend.example.com/api/items"));

        Assert.IsFalse(result.Headers.Contains("Authorization"));
        Assert.IsFalse(result.Headers.Contains("Cookie"));
        Assert.IsFalse(result.Headers.Contains("X-Api-Key"));
        Assert.Contains("abc", result.Headers.GetValues("X-Trace").ToList());
    }

    [TestMethod]
    public void CreateProxyHttpRequest_CredentialsOptedInForAllowedHost_AreForwarded()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Get;
        context.Request.Headers.Authorization = "Bearer token";

        var result = context.CreateProxyHttpRequest(
            new Uri("https://Backend.Example.com/api/items"),
            forwardCredentials: true,
            credentialAllowedHosts: ["backend.example.com"]);

        Assert.AreEqual("Bearer token", result.Headers.GetValues("Authorization").Single());
    }

    [TestMethod]
    public void CreateProxyHttpRequest_CredentialsOptedInForHostNotAllowed_AreStripped()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Get;
        context.Request.Headers.Authorization = "Bearer token";
        context.Request.Headers.Cookie = "session=secret";

        var result = context.CreateProxyHttpRequest(
            new Uri("https://attacker.example.net/collect"),
            forwardCredentials: true,
            credentialAllowedHosts: ["backend.example.com"]);

        Assert.IsFalse(result.Headers.Contains("Authorization"));
        Assert.IsFalse(result.Headers.Contains("Cookie"));
    }

    [TestMethod]
    public void CreateProxyHttpRequest_CredentialsAllowedHostsWithoutOptIn_AreStripped()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Get;
        context.Request.Headers.Authorization = "Bearer token";

        var result = context.CreateProxyHttpRequest(
            new Uri("https://backend.example.com/api/items"),
            forwardCredentials: false,
            credentialAllowedHosts: ["backend.example.com"]);

        Assert.IsFalse(result.Headers.Contains("Authorization"));
    }

    [TestMethod]
    public void CreateProxyHttpRequest_RelativeUri_Throws()
    {
        var context = new DefaultHttpContext();

        Assert.ThrowsExactly<ArgumentException>(() =>
            context.CreateProxyHttpRequest(new Uri("/api/items", UriKind.Relative)));
    }

    [TestMethod]
    public void CreateProxyHttpRequest_NonHttpScheme_Throws()
    {
        var context = new DefaultHttpContext();

        Assert.ThrowsExactly<ArgumentException>(() =>
            context.CreateProxyHttpRequest(new Uri("file:///etc/passwd")));
    }

    [TestMethod]
    public void IsLocal_LoopbackToLoopbackWithoutForwardingHeaders_ReturnsTrue()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Loopback;
        context.Connection.LocalIpAddress = IPAddress.Loopback;

        Assert.IsTrue(context.Request.IsLocal());
    }

    [TestMethod]
    public void IsLocal_RelayedByProxyOnSameHost_ForwardedFor_ReturnsFalse()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Loopback;
        context.Connection.LocalIpAddress = IPAddress.Loopback;
        context.Request.Headers["X-Forwarded-For"] = "203.0.113.7";

        Assert.IsFalse(context.Request.IsLocal());
    }

    [TestMethod]
    public void IsLocal_RelayedByProxyOnSameHost_ForwardedProto_ReturnsFalse()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Loopback;
        context.Connection.LocalIpAddress = IPAddress.Loopback;
        context.Request.Headers["X-Forwarded-Proto"] = "https";

        Assert.IsFalse(context.Request.IsLocal());
    }

    [TestMethod]
    public void IsLocal_RelayedWithStandardForwardedHeader_ReturnsFalse()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Loopback;
        context.Connection.LocalIpAddress = IPAddress.Loopback;
        context.Request.Headers["Forwarded"] = "for=203.0.113.7;proto=https";

        Assert.IsFalse(context.Request.IsLocal());
    }

    [TestMethod]
    public void IsLocal_UnknownAddressesWithoutHeaders_ReturnsTrue()
    {
        // In-memory servers (TestServer) and unix sockets report no addresses.
        var context = new DefaultHttpContext();

        Assert.IsTrue(context.Request.IsLocal());
    }

    [TestMethod]
    public void IsLocal_UnknownAddressesWithForwardingHeader_ReturnsFalse()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Forwarded-For"] = "203.0.113.7";

        Assert.IsFalse(context.Request.IsLocal());
    }

    [TestMethod]
    public void IsLocal_RemoteDiffersFromLocal_ReturnsFalse()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse("192.168.1.20");
        context.Connection.LocalIpAddress = IPAddress.Parse("192.168.1.10");

        Assert.IsFalse(context.Request.IsLocal());
    }

    [TestMethod]
    public void IsLocal_LoopbackRemoteWithoutLocalAddress_ReturnsTrue()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Loopback;

        Assert.IsTrue(context.Request.IsLocal());
    }
}
