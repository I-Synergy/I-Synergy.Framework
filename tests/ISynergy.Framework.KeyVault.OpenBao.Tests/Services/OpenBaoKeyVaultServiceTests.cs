using ISynergy.Framework.KeyVault.OpenBao.Services;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using VaultSharp;
using VaultSharp.V1;
using VaultSharp.V1.Commons;
using VaultSharp.V1.SecretsEngines;
using VaultSharp.V1.SecretsEngines.KeyValue;
using VaultSharp.V1.SecretsEngines.KeyValue.V2;

namespace ISynergy.Framework.KeyVault.OpenBao.Tests.Services;

[TestClass]
public class OpenBaoKeyVaultServiceTests
{
    private Mock<IVaultClient> _mockClient = null!;
    private Mock<IKeyValueSecretsEngineV2> _mockKvV2 = null!;
    private OpenBaoKeyVaultService _service = null!;

    [TestInitialize]
    public void Initialize()
    {
        _mockKvV2 = new Mock<IKeyValueSecretsEngineV2>();

        var mockKvEngine = new Mock<IKeyValueSecretsEngine>();
        mockKvEngine.SetupGet(e => e.V2).Returns(_mockKvV2.Object);

        var mockSecrets = new Mock<ISecretsEngine>();
        mockSecrets.SetupGet(s => s.KeyValue).Returns(mockKvEngine.Object);

        var mockV1 = new Mock<IVaultClientV1>();
        mockV1.SetupGet(v => v.Secrets).Returns(mockSecrets.Object);

        _mockClient = new Mock<IVaultClient>();
        _mockClient.SetupGet(c => c.V1).Returns(mockV1.Object);

        _service = new OpenBaoKeyVaultService(_mockClient.Object);
    }

    [TestMethod]
    public async Task GetSecretAsync_ReturnsExpectedData()
    {
        var secretData = new Dictionary<string, string> { ["key"] = "value" };
        var secretDataWrapper = new SecretData<Dictionary<string, string>> { Data = secretData };
        var response = new Secret<SecretData<Dictionary<string, string>>>
        {
            Data = secretDataWrapper
        };

        _mockKvV2
            .Setup(kv => kv.ReadSecretAsync<Dictionary<string, string>>(
                "test/path", It.IsAny<int?>(), "mymount", It.IsAny<string>()))
            .ReturnsAsync(response);

        var result = await _service.GetSecretAsync("test/path", "mymount", TestContext.CancellationToken);

        Assert.HasCount(1, result);
        Assert.AreEqual("value", result["key"]);
    }

    [TestMethod]
    public async Task SetSecretAsync_CallsWriteSecretAsync()
    {
        IDictionary<string, object> data = new Dictionary<string, object> { ["key"] = "value" };

        _mockKvV2
            .Setup(kv => kv.WriteSecretAsync(
                "test/path", data, It.IsAny<int?>(), "mymount"))
            .ReturnsAsync(new Secret<CurrentSecretMetadata> { Data = new CurrentSecretMetadata() });

        await _service.SetSecretAsync("test/path", data, "mymount", TestContext.CancellationToken);

        _mockKvV2.Verify(
            kv => kv.WriteSecretAsync(
                "test/path", data, It.IsAny<int?>(), "mymount"),
            Times.Once);
    }

    [TestMethod]
    public async Task ListPathsAsync_ReturnsKeys()
    {
        var listResult = new Secret<ListInfo>
        {
            Data = new ListInfo { Keys = ["key1", "key2"] }
        };

        _mockKvV2
            .Setup(kv => kv.ReadSecretPathsAsync("base/path", "mymount", It.IsAny<string>()))
            .ReturnsAsync(listResult);

        var paths = await _service.ListPathsAsync("base/path", "mymount", TestContext.CancellationToken);

        Assert.HasCount(2, paths);
        Assert.Contains("key1", paths.ToList());
        Assert.Contains("key2", paths.ToList());
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("/app")]
    [DataRow("app//db")]
    [DataRow("app/./db")]
    [DataRow("app/../db")]
    [DataRow("app/%2e%2e/db")]
    [DataRow("app?version=1")]
    [DataRow("app#db")]
    [DataRow("app\\db")]
    [DataRow("app\ndb")]
    public async Task Operations_InvalidPathOrMountPoint_ThrowBeforeAnyRequest(string value)
    {
        var data = new Dictionary<string, object> { ["key"] = "value" };
        var token = TestContext.CancellationToken;

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => _service.GetSecretAsync(value, "secret", token));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => _service.GetSecretAsync("app", value, token));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => _service.SetSecretAsync(value, data, "secret", token));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => _service.SetSecretAsync("app", data, value, token));
        await Assert.ThrowsExactlyAsync<ArgumentException>(() => _service.ListPathsAsync("app", value, token));

        // An empty path lists the root, and a single trailing slash is the folder form that a listing returns.
        if (value.Length > 0)
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => _service.ListPathsAsync(value, "secret", token));

        Assert.IsEmpty(_mockKvV2.Invocations);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("app/")]
    public async Task ListPathsAsync_RootOrFolderForm_IsSent(string path)
    {
        _mockKvV2
            .Setup(kv => kv.ReadSecretPathsAsync(path, "secret", It.IsAny<string>()))
            .ReturnsAsync(new Secret<ListInfo> { Data = new ListInfo { Keys = ["key1"] } });

        var paths = await _service.ListPathsAsync(path, "secret", TestContext.CancellationToken);

        Assert.HasCount(1, paths);
    }

    public TestContext TestContext { get; set; }
}
