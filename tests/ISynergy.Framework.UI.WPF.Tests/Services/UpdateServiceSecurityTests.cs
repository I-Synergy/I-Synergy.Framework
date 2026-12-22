using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Globalization.Abstractions.Services;
using ISynergy.Framework.Mvvm.Abstractions.Services;
using ISynergy.Framework.UI.Options;
using Microsoft.Extensions.Options;
using Moq;
using System.IO;
using System.Net.Http;
using System.Reflection;

#pragma warning disable IL2075, IL2077, IL2080

namespace ISynergy.Framework.UI.WPF.Services;

/// <summary>
/// Covers the configuration checks of the internal UpdateService that run before any network access.
/// </summary>
[TestClass]
[OSCondition(OperatingSystems.Windows)]
public class UpdateServiceSecurityTests
{
    private sealed class ThrowingFactory : IHttpClientFactory
    {
        public int Calls { get; private set; }

        public HttpClient CreateClient(string name)
        {
            Calls++;
            throw new InvalidOperationException("The network must not be reached.");
        }
    }

    private static readonly Type ServiceType = typeof(UpdateOptions).Assembly
        .GetType("ISynergy.Framework.UI.Services.UpdateService", throwOnError: true)!;

    private static (object Service, ThrowingFactory Factory) Create(UpdateOptions options)
    {
        var factory = new ThrowingFactory();
        var language = new Mock<ILanguageService>();
        language.Setup(l => l.GetString(It.IsAny<string>())).Returns<string>(k => k);
        var service = Activator.CreateInstance(
            ServiceType,
            factory,
            new Mock<IInfoService>().Object,
            new Mock<IDialogService>().Object,
            language.Object,
            Microsoft.Extensions.Options.Options.Create(options))!;
        return (service, factory);
    }

    private static async Task<Exception> GetUpdateFailureAsync(UpdateOptions options)
    {
        var (service, factory) = Create(options);
        var method = ServiceType.GetMethod("GetUpdateAsync", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Exception? failure = null;
        try
        {
            await (Task<string>)method.Invoke(service, [options.ApplicationId])!;
        }
        catch (Exception ex)
        {
            failure = ex;
        }

        Assert.IsNotNull(failure, "Expected the update to be refused.");
        Assert.AreEqual(0, factory.Calls);
        return failure!;
    }

    [TestMethod]
    public void Constructor_NullOptions_Throws()
    {
        var ex = Assert.ThrowsExactly<TargetInvocationException>(() => Activator.CreateInstance(
            ServiceType,
            new ThrowingFactory(),
            new Mock<IInfoService>().Object,
            new Mock<IDialogService>().Object,
            new Mock<ILanguageService>().Object,
            null));

        Assert.IsInstanceOfType<ArgumentNullException>(ex.InnerException);
    }

    [TestMethod]
    public async Task DownloadAndInstallUpdateAsync_NoFilename_ReturnsWithoutDownloading()
    {
        var (service, factory) = Create(new UpdateOptions { DownloadEndpoint = "https://example.invalid/app.msi" });

        await (Task)ServiceType.GetMethod("DownloadAndInstallUpdateAsync")!.Invoke(service, null)!;

        Assert.AreEqual(0, factory.Calls);
    }

    [TestMethod]
    public async Task GetUpdateAsync_NoFilename_ThrowsNotSupported()
    {
        var ex = await GetUpdateFailureAsync(new UpdateOptions { DownloadEndpoint = "https://example.invalid/app.msi" });

        Assert.IsInstanceOfType<NotSupportedException>(ex);
    }

    [TestMethod]
    [DataRow("http://example.invalid/app.msi")]
    [DataRow("ftp://example.invalid/app.msi")]
    [DataRow("not a uri")]
    [DataRow("")]
    [DataRow(null)]
    public async Task GetUpdateAsync_NonHttpsDownloadEndpoint_IsRejectedBeforeNetwork(string? endpoint)
    {
        var ex = await GetUpdateFailureAsync(new UpdateOptions { Filename = "app.msi", DownloadEndpoint = endpoint });

        Assert.IsInstanceOfType<InvalidOperationException>(ex);
        Assert.Contains(nameof(UpdateOptions.DownloadEndpoint), ex.Message);
    }

    [TestMethod]
    [DataRow("zz")]
    [DataRow("abcd")]
    public async Task GetUpdateAsync_MalformedExpectedSha256_IsRejectedBeforeNetwork(string hash)
    {
        var ex = await GetUpdateFailureAsync(new UpdateOptions
        {
            Filename = "app.msi",
            DownloadEndpoint = "https://example.invalid/app.msi",
            ExpectedSha256 = hash
        });

        Assert.IsInstanceOfType<InvalidOperationException>(ex);
        Assert.Contains("SHA-256", ex.Message);
    }

    [TestMethod]
    [DataRow("..")]
    [DataRow(".")]
    [DataRow("dir/")]
    public async Task GetUpdateAsync_InvalidFilename_IsRejectedBeforeNetwork(string filename)
    {
        var ex = await GetUpdateFailureAsync(new UpdateOptions
        {
            Filename = filename,
            DownloadEndpoint = "https://example.invalid/app.msi"
        });

        Assert.IsInstanceOfType<InvalidOperationException>(ex);
    }

    [TestMethod]
    public async Task GetUpdateAsync_NoVerificationConfigured_IsRejectedBeforeNetwork()
    {
        var ex = await GetUpdateFailureAsync(new UpdateOptions
        {
            Filename = "app.msi",
            DownloadEndpoint = "https://example.invalid/app.msi"
        });

        Assert.IsInstanceOfType<InvalidOperationException>(ex);
        Assert.Contains(nameof(UpdateOptions.ExpectedPublisher), ex.Message);
    }

    [TestMethod]
    public void ResolveUpdatePath_TraversalFilename_StaysInTempDirectory()
    {
        var method = ServiceType.GetMethod("ResolveUpdatePath", BindingFlags.Static | BindingFlags.NonPublic)!;

        var path = (string)method.Invoke(null, [@"..\..\Windows\evil.msi"])!;

        Assert.AreEqual(Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar), Path.GetDirectoryName(path));
        Assert.AreEqual("evil.msi", Path.GetFileName(path));
    }
}
