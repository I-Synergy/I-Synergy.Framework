using Azure;
using Azure.Core;
using Azure.Security.KeyVault.Secrets;
using ISynergy.Framework.KeyVault.Azure.Services;

namespace ISynergy.Framework.KeyVault.Azure.Tests.Services;

/// <summary>
/// Tests <see cref="AzureKeyVaultService"/> against an in-memory secret store. No request reaches Azure.
/// </summary>
[TestClass]
public class AzureKeyVaultServiceTests
{
    private FakeSecretClient _client = null!;
    private AzureKeyVaultService _service = null!;

    [TestInitialize]
    public void Initialize()
    {
        _client = new FakeSecretClient();
        _service = new AzureKeyVaultService(_client);
    }

    [TestMethod]
    public async Task SetAndGet_RoundTrip_ReturnsTheWrittenFields()
    {
        await _service.SetSecretAsync("app/db", new Dictionary<string, object>
        {
            ["user"] = "alice",
            ["password"] = "p4ss"
        }, "secret", TestContext.CancellationToken);

        var result = await _service.GetSecretAsync("app/db", "secret", TestContext.CancellationToken);

        Assert.HasCount(2, result);
        Assert.AreEqual("alice", result["user"]);
        Assert.AreEqual("p4ss", result["password"]);
    }

    [TestMethod]
    public async Task GetSecretAsync_LegacySecretUnderThePathName_ReturnsTheValue()
    {
        _client.Secrets["secret--app-db"] = "legacy";

        var result = await _service.GetSecretAsync("app/db", "secret", TestContext.CancellationToken);

        Assert.AreEqual("legacy", result["value"]);
    }

    [TestMethod]
    public async Task GetSecretAsync_FieldsAndLegacySecret_ReturnsTheFieldsOnly()
    {
        _client.Secrets["secret--app-db"] = "legacy";
        await _service.SetSecretAsync("app/db", new Dictionary<string, object> { ["user"] = "alice" }, "secret", TestContext.CancellationToken);

        var result = await _service.GetSecretAsync("app/db", "secret", TestContext.CancellationToken);

        Assert.HasCount(1, result);
        Assert.AreEqual("alice", result["user"]);
    }

    [TestMethod]
    public async Task GetSecretAsync_DisabledField_IsSkipped()
    {
        await _service.SetSecretAsync("app/db", new Dictionary<string, object> { ["user"] = "alice", ["old"] = "x" }, "secret", TestContext.CancellationToken);
        _client.Disabled.Add("secret--app-db-old");

        var result = await _service.GetSecretAsync("app/db", "secret", TestContext.CancellationToken);

        Assert.IsFalse(result.ContainsKey("old"));
        Assert.AreEqual("alice", result["user"]);
    }

    [TestMethod]
    public async Task GetSecretAsync_NothingStored_ThrowsNotFound()
    {
        var exception = await Assert.ThrowsExactlyAsync<RequestFailedException>(
            () => _service.GetSecretAsync("app/missing", "secret", TestContext.CancellationToken));

        Assert.AreEqual(404, exception.Status);
    }

    [TestMethod]
    public async Task SetSecretAsync_NameWithInvalidCharacters_ThrowsArgumentException()
    {
        await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => _service.SetSecretAsync("app/db.v1", new Dictionary<string, object> { ["user"] = "alice" }, "secret", TestContext.CancellationToken));

        Assert.IsEmpty(_client.Secrets);
    }

    [TestMethod]
    public async Task GetSecretAsync_NameLongerThan127Characters_ThrowsArgumentException()
    {
        var path = new string('a', 130);

        await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => _service.GetSecretAsync(path, "secret", TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task ListPathsAsync_Always_IsNotSupported()
    {
        await Assert.ThrowsExactlyAsync<NotSupportedException>(() => _service.ListPathsAsync("app", "secret", TestContext.CancellationToken));
    }

    public TestContext TestContext { get; set; }

    /// <summary>
    /// In-memory replacement for <see cref="SecretClient"/>. Only the calls the service makes are implemented.
    /// </summary>
    private sealed class FakeSecretClient : SecretClient
    {
        public Dictionary<string, string> Secrets { get; } = new(StringComparer.Ordinal);

        public HashSet<string> Disabled { get; } = new(StringComparer.Ordinal);

        public override Response<KeyVaultSecret> GetSecret(string name, string? version = null, CancellationToken cancellationToken = default) =>
            GetSecretAsync(name, version, null, cancellationToken).GetAwaiter().GetResult();

        public override Task<Response<KeyVaultSecret>> GetSecretAsync(string name, string? version, SecretContentType? outContentType, CancellationToken cancellationToken = default)
        {
            if (!Secrets.TryGetValue(name, out var value))
                throw new RequestFailedException(404, "Secret not found.");

            return Task.FromResult(Response.FromValue(new KeyVaultSecret(name, value), null!));
        }

        public override Task<Response<KeyVaultSecret>> SetSecretAsync(string name, string value, CancellationToken cancellationToken = default)
        {
            Secrets[name] = value;
            return Task.FromResult(Response.FromValue(new KeyVaultSecret(name, value), null!));
        }

        public override AsyncPageable<SecretProperties> GetPropertiesOfSecretsAsync(CancellationToken cancellationToken = default)
        {
            var properties = Secrets.Keys
                .Select(name => new SecretProperties(name) { Enabled = !Disabled.Contains(name) })
                .ToList();

            return AsyncPageable<SecretProperties>.FromPages([Page<SecretProperties>.FromValues(properties, null, null!)]);
        }
    }
}
