using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Core.Utilities;
using ISynergy.Framework.Globalization.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.UI.Options;
using Microsoft.Extensions.Options;
using Moq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;

namespace SecurityAudit;

/// <summary>
/// Findings 1 and 10. UpdateService downloads from a configurable endpoint into %TEMP% and starts the file
/// with ShellExecute, with no HTTPS requirement, no signature or hash check, and no handling of a failed download.
/// The "payload" is a harmless .cmd file that only writes a marker file. Everything is created under %TEMP%
/// with random names and removed afterwards. The internet check inside the service pings a public DNS name,
/// so the tests are inconclusive when offline.
/// Each test asserts the SECURE behaviour, so it fails while the flaw exists.
/// </summary>
[TestClass]
public class WpfUpdateServiceProof
{
    private sealed class StubHandler(HttpStatusCode status, byte[] body) : HttpMessageHandler
    {
        public Uri? RequestedUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestedUri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new ByteArrayContent(body) });
        }
    }

    private sealed class StubFactory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private static (object Service, Type Type) Create(StubHandler handler, UpdateOptions options)
    {
        var type = typeof(UpdateOptions).Assembly.GetType("ISynergy.Framework.UI.Services.UpdateService", throwOnError: true)!;
        var info = new Mock<IInfoService>();
        info.SetupGet(i => i.ProductVersion).Returns(new Version(1, 0, 0, 0));
        var service = Activator.CreateInstance(type,
            new StubFactory(handler),
            info.Object,
            new Mock<IDialogService>().Object,
            new Mock<ILanguageService>().Object,
            Options.Create(options))!;
        return (service, type);
    }

    private static async Task RequireInternetAsync()
    {
        if (!await NetworkUtility.IsInternetConnectionAvailable())
            Assert.Inconclusive("No internet (ICMP to dns.google); UpdateService refuses to run offline.");
    }

    private static void SafeDelete(string path)
    {
        // The launched payload may still hold the file for a moment.
        for (var i = 0; i < 20; i++)
        {
            try { File.Delete(path); return; }
            catch (IOException) { Thread.Sleep(250); }
        }
    }

    /// <summary>Invokes the service; a fix may refuse by throwing, which is also a secure outcome.</summary>
    private static async Task TryInvokeAsync(object service, Type type, string method, bool nonPublic = false, object?[]? args = null)
    {
        var flags = BindingFlags.Instance | (nonPublic ? BindingFlags.NonPublic : BindingFlags.Public);
        try
        {
            await (Task)type.GetMethod(method, flags)!.Invoke(service, args)!;
        }
        catch (Exception)
        {
            // Refused: nothing may have been launched or written, which the caller asserts.
        }
    }

    private static string NewName(string extension) => $"isyn-audit-{Guid.NewGuid():N}{extension}";

    private static string MarkerScript(string markerPath) => $"@echo off\r\necho executed> \"{markerPath}\"\r\n";

    private static async Task<bool> WaitForFileAsync(string path, TimeSpan timeout)
    {
        var until = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < until)
        {
            if (File.Exists(path)) return true;
            await Task.Delay(100);
        }
        return File.Exists(path);
    }

    [TestMethod]
    public async Task PlainHttpEndpoint_UnsignedFile_MustNotBeLaunched()
    {
        await RequireInternetAsync();
        var name = NewName(".cmd");
        var marker = Path.Combine(Path.GetTempPath(), NewName(".marker"));
        var tempFile = Path.Combine(Path.GetTempPath(), name);
        try
        {
            var handler = new StubHandler(HttpStatusCode.OK, Encoding.ASCII.GetBytes(MarkerScript(marker)));
            var (service, type) = Create(handler, new UpdateOptions { Filename = name, DownloadEndpoint = "http://update.example.invalid/app.cmd" });

            await TryInvokeAsync(service, type, "DownloadAndInstallUpdateAsync");

            var launched = await WaitForFileAsync(marker, TimeSpan.FromSeconds(5));
            Assert.IsFalse(launched, "An unsigned file fetched over plain http was executed.");
        }
        finally
        {
            SafeDelete(marker);
            SafeDelete(tempFile);
        }
    }

    [TestMethod]
    public async Task FailedDownload_MustNotLaunchAFilePlantedInTemp()
    {
        await RequireInternetAsync();
        var name = NewName(".cmd");
        var marker = Path.Combine(Path.GetTempPath(), NewName(".marker"));
        var tempFile = Path.Combine(Path.GetTempPath(), name);
        try
        {
            // A local process pre-plants the predictable file name.
            File.WriteAllText(tempFile, MarkerScript(marker));

            var handler = new StubHandler(HttpStatusCode.InternalServerError, []);
            var (service, type) = Create(handler, new UpdateOptions { Filename = name, DownloadEndpoint = "https://update.example.invalid/app.cmd" });

            await TryInvokeAsync(service, type, "DownloadAndInstallUpdateAsync");

            var launched = await WaitForFileAsync(marker, TimeSpan.FromSeconds(5));
            Assert.IsFalse(launched, "The download failed (HTTP 500) but the stale planted file was executed.");
        }
        finally
        {
            SafeDelete(marker);
            SafeDelete(tempFile);
        }
    }

    [TestMethod]
    public async Task ShortDownload_MustReplaceALongerExistingFileCompletely()
    {
        await RequireInternetAsync();
        var name = NewName(".bin");
        var tempFile = Path.Combine(Path.GetTempPath(), name);
        try
        {
            File.WriteAllText(tempFile, "BBBBBBBBBB");
            var handler = new StubHandler(HttpStatusCode.OK, "AAA"u8.ToArray());
            var (service, type) = Create(handler, new UpdateOptions { Filename = name, DownloadEndpoint = "https://update.example.invalid/app.bin" });

            await TryInvokeAsync(service, type, "GetUpdateAsync", nonPublic: true, args: [0]);

            Assert.AreEqual("AAA", File.ReadAllText(tempFile), "OpenWrite() does not truncate, so the file is a hybrid of old and new bytes.");
        }
        finally
        {
            SafeDelete(tempFile);
        }
    }

    [TestMethod]
    public async Task DownloadFilename_MustNotEscapeTheTempDirectory()
    {
        await RequireInternetAsync();
        var leaf = NewName(".txt");
        var escaped = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "..", leaf));
        try
        {
            var handler = new StubHandler(HttpStatusCode.OK, "x"u8.ToArray());
            var (service, type) = Create(handler, new UpdateOptions { Filename = Path.Combine("..", leaf), DownloadEndpoint = "https://update.example.invalid/app.txt" });

            await TryInvokeAsync(service, type, "GetUpdateAsync", nonPublic: true, args: [0]);

            Assert.IsFalse(File.Exists(escaped), $"The download wrote outside the temp directory: {escaped}");
        }
        finally
        {
            SafeDelete(escaped);
            SafeDelete(Path.Combine(Path.GetTempPath(), leaf));
        }
    }
}
