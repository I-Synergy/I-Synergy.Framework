using Microsoft.Extensions.Options;
using NugetUnlister.Options;
using System.Net;
using System.Net.Http;
using System.Reflection;

namespace SecurityAudit;

/// <summary>
/// Finding 9. NugetService.UnlistPackageAsync used to build one command-line string from the typed package id
/// and the API key and start nuget.exe. A package id could inject a second -src, and the key was on the process
/// command line. Unlisting now goes through the nuget.org HTTP API, so the proof checks the request:
/// an injection-style id must be rejected before any request, and the key may only travel in a header.
/// The key below is a made-up marker. The handler is a stub, so nothing is sent to any feed.
/// Each test asserts the SECURE behaviour, so it fails if the flaw returns.
/// </summary>
[TestClass]
public class NugetUnlisterArgumentProof
{
    private const string FakeApiKey = "AUDIT-MARKER-KEY-123";

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<(HttpMethod Method, Uri? Uri, string? Key)> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var key = request.Headers.TryGetValues("X-NuGet-ApiKey", out var values) ? values.FirstOrDefault() : null;
            Requests.Add((request.Method, request.RequestUri, key));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }

    private sealed class StubFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    /// <summary>Runs UnlistPackageAsync; returns the exception it refused with, or null.</summary>
    private static async Task<Exception?> UnlistAsync(RecordingHandler handler, string packageId, string version)
    {
        var serviceType = typeof(NugetOptions).Assembly.GetType("NugetUnlister.Services.NugetService", throwOnError: true)!;
        var service = Activator.CreateInstance(serviceType, new StubFactory(handler), Options.Create(new NugetOptions { ApiKey = FakeApiKey }))!;

        try
        {
            await (Task)serviceType.GetMethod("UnlistPackageAsync", BindingFlags.Public | BindingFlags.Instance)!
                .Invoke(service, [packageId, version, CancellationToken.None])!;
            return null;
        }
        catch (TargetInvocationException ex)
        {
            return ex.InnerException;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    [TestMethod]
    public async Task Control_NormalPackageId_SendsOneDeleteWithTheKeyInAHeaderOnly()
    {
        var handler = new RecordingHandler();
        var refused = await UnlistAsync(handler, "Some.Package", "1.0.0");

        Assert.IsNull(refused);
        Assert.HasCount(1, handler.Requests);
        var request = handler.Requests[0];
        Assert.AreEqual(HttpMethod.Delete, request.Method);
        Assert.AreEqual("https://www.nuget.org/api/v2/package/Some.Package/1.0.0", request.Uri?.AbsoluteUri);
        Assert.AreEqual(FakeApiKey, request.Key);
    }

    [TestMethod]
    [DataRow("Foo -src https://evil.example")]
    [DataRow("../x")]
    [DataRow("Foo/Bar")]
    [DataRow("Foo\n")]
    public async Task InjectionStylePackageId_MustBeRejectedBeforeAnyRequest(string packageId)
    {
        var handler = new RecordingHandler();
        var refused = await UnlistAsync(handler, packageId, "1.0.0");

        Assert.IsInstanceOfType<ArgumentException>(refused, "The package id was not rejected.");
        Assert.IsEmpty(handler.Requests, "A request was sent for an invalid package id.");
    }

    [TestMethod]
    public async Task ApiKey_MustNeverAppearInTheRequestUri()
    {
        var handler = new RecordingHandler();
        await UnlistAsync(handler, "Some.Package", "1.0.0");

        Assert.HasCount(1, handler.Requests);
        Assert.DoesNotContain(FakeApiKey, handler.Requests[0].Uri!.OriginalString);
    }
}
