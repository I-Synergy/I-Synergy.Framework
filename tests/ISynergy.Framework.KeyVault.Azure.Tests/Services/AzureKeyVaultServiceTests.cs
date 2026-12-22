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

    [TestMethod]
    public async Task GetSecretAsync_SiblingPaths_DoNotLeakIntoParentPath()
    {
        await _service.SetSecretAsync("app", new Dictionary<string, object> { ["user"] = "alice" }, "secret", TestContext.CancellationToken);
        await _service.SetSecretAsync("app/db", new Dictionary<string, object> { ["password"] = "db-pass" }, "secret", TestContext.CancellationToken);
        await _service.SetSecretAsync("app-prod", new Dictionary<string, object> { ["token"] = "prod-token" }, "secret", TestContext.CancellationToken);

        var result = await _service.GetSecretAsync("app", "secret", TestContext.CancellationToken);

        Assert.HasCount(1, result);
        Assert.AreEqual("alice", result["user"]);
    }

    [TestMethod]
    public async Task GetSecretAsync_DashedKeyOnSamePath_IsReturned()
    {
        await _service.SetSecretAsync("app", new Dictionary<string, object> { ["db-password"] = "x" }, "secret", TestContext.CancellationToken);

        var result = await _service.GetSecretAsync("app", "secret", TestContext.CancellationToken);

        Assert.AreEqual("x", result["db-password"]);
    }

    [TestMethod]
    public async Task SetSecretAsync_WritesExactAddressTags()
    {
        await _service.SetSecretAsync("app/db", new Dictionary<string, object> { ["user"] = "alice" }, "secret", TestContext.CancellationToken);

        var tags = _client.TagsByName["secret--app-db-user"];
        Assert.AreEqual("app/db", tags["isynergy-path"]);
        Assert.AreEqual("user", tags["isynergy-key"]);
        Assert.AreEqual("secret", tags["isynergy-mount"]);
    }

    [TestMethod]
    public async Task SetSecretAsync_SameNameForAnotherPath_ThrowsAndKeepsOriginal()
    {
        await _service.SetSecretAsync("a/b", new Dictionary<string, object> { ["c"] = "original" }, "secret", TestContext.CancellationToken);
        _client.Calls = 0;

        await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => _service.SetSecretAsync("a-b", new Dictionary<string, object> { ["c"] = "overwrite" }, "secret", TestContext.CancellationToken));

        Assert.AreEqual("original", _client.Secrets["secret--a-b-c"]);
    }

    [TestMethod]
    public async Task SetSecretAsync_SameAddressAgain_OverwritesValue()
    {
        await _service.SetSecretAsync("a/b", new Dictionary<string, object> { ["c"] = "first" }, "secret", TestContext.CancellationToken);
        await _service.SetSecretAsync("a/b", new Dictionary<string, object> { ["c"] = "second" }, "secret", TestContext.CancellationToken);

        var result = await _service.GetSecretAsync("a/b", "secret", TestContext.CancellationToken);

        Assert.AreEqual("second", result["c"]);
    }

    [TestMethod]
    public async Task SetSecretAsync_UntaggedLegacySecretWithSameName_IsOverwritten()
    {
        _client.Secrets["secret--a-b-c"] = "legacy";

        await _service.SetSecretAsync("a/b", new Dictionary<string, object> { ["c"] = "new" }, "secret", TestContext.CancellationToken);

        Assert.AreEqual("new", _client.Secrets["secret--a-b-c"]);
    }

    [TestMethod]
    [DataRow("app//db")]
    [DataRow("/app")]
    [DataRow("app/")]
    [DataRow("app--db")]
    [DataRow("app-/db")]
    [DataRow("-app")]
    [DataRow("")]
    public async Task GetSecretAsync_AmbiguousPath_ThrowsBeforeAnyVaultCall(string path)
    {
        await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => _service.GetSecretAsync(path, "secret", TestContext.CancellationToken));

        Assert.AreEqual(0, _client.Calls);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("a/b")]
    [DataRow("x-")]
    [DataRow("-x")]
    [DataRow("x--y")]
    public async Task SetSecretAsync_AmbiguousKey_ThrowsBeforeAnyVaultCall(string key)
    {
        await Assert.ThrowsExactlyAsync<ArgumentException>(
            () => _service.SetSecretAsync("app", new Dictionary<string, object> { ["ok"] = "1", [key] = "2" }, "secret", TestContext.CancellationToken));

        Assert.AreEqual(0, _client.Calls);
        Assert.IsEmpty(_client.Secrets);
    }

    [TestMethod]
    public async Task GetSecretAsync_NormalPath_ReturnsFieldsAsBefore()
    {
        await _service.SetSecretAsync("app/smtp", new Dictionary<string, object> { ["password"] = "pw", ["host"] = "mail" }, "secret", TestContext.CancellationToken);

        var result = await _service.GetSecretAsync("app/smtp", "secret", TestContext.CancellationToken);

        Assert.HasCount(2, result);
        Assert.AreEqual("pw", result["password"]);
        Assert.AreEqual("mail", result["host"]);
    }

    [TestMethod]
    [DataRow("tenants/globex")]
    [DataRow("tenants-globex")]
    public async Task GetSecretAsync_NameBelongsToAFieldOfAnotherPath_ThrowsNotFound(string path)
    {
        await _service.SetSecretAsync("tenants", new Dictionary<string, object> { ["globex"] = "value" }, "secret", TestContext.CancellationToken);

        var exception = await Assert.ThrowsExactlyAsync<RequestFailedException>(
            () => _service.GetSecretAsync(path, "secret", TestContext.CancellationToken));

        Assert.AreEqual(404, exception.Status);
    }

    [TestMethod]
    public async Task GetSecretAsync_PartiallyTaggedSecret_IsNotMatchedByPrefix()
    {
        _client.Secrets["secret--app-db-user"] = "other";
        _client.TagsByName["secret--app-db-user"] = new Dictionary<string, string> { ["isynergy-key"] = "user" };

        await Assert.ThrowsExactlyAsync<RequestFailedException>(
            () => _service.GetSecretAsync("app", "secret", TestContext.CancellationToken));
    }

    public TestContext TestContext { get; set; }

    /// <summary>
    /// In-memory replacement for <see cref="SecretClient"/>. Only the calls the service makes are implemented.
    /// </summary>
    private sealed class FakeSecretClient : SecretClient
    {
        public Dictionary<string, string> Secrets { get; } = new(StringComparer.Ordinal);

        public Dictionary<string, Dictionary<string, string>> TagsByName { get; } = new(StringComparer.Ordinal);

        public HashSet<string> Disabled { get; } = new(StringComparer.Ordinal);

        /// <summary>
        /// Number of calls that reached the fake vault.
        /// </summary>
        public int Calls { get; set; }

        public override Response<KeyVaultSecret> GetSecret(string name, string? version = null, CancellationToken cancellationToken = default) =>
            GetSecretAsync(name, version, null, cancellationToken).GetAwaiter().GetResult();

        public override Task<Response<KeyVaultSecret>> GetSecretAsync(string name, string? version, SecretContentType? outContentType, CancellationToken cancellationToken = default)
        {
            Calls++;

            if (!Secrets.TryGetValue(name, out var value))
                throw new RequestFailedException(404, "Secret not found.");

            var secret = new KeyVaultSecret(name, value);
            if (TagsByName.TryGetValue(name, out var tags))
                foreach (var tag in tags)
                    secret.Properties.Tags[tag.Key] = tag.Value;

            return Task.FromResult(Response.FromValue(secret, null!));
        }

        public override Task<Response<KeyVaultSecret>> SetSecretAsync(string name, string value, CancellationToken cancellationToken = default)
        {
            Calls++;
            Secrets[name] = value;
            return Task.FromResult(Response.FromValue(new KeyVaultSecret(name, value), null!));
        }

        public override Task<Response<KeyVaultSecret>> SetSecretAsync(KeyVaultSecret secret, CancellationToken cancellationToken = default)
        {
            Calls++;
            Secrets[secret.Name] = secret.Value;
            TagsByName[secret.Name] = new Dictionary<string, string>(secret.Properties.Tags, StringComparer.Ordinal);
            return Task.FromResult(Response.FromValue(secret, null!));
        }

        public override AsyncPageable<SecretProperties> GetPropertiesOfSecretsAsync(CancellationToken cancellationToken = default)
        {
            Calls++;

            var properties = Secrets.Keys
                .Select(name =>
                {
                    var item = new SecretProperties(name) { Enabled = !Disabled.Contains(name) };
                    if (TagsByName.TryGetValue(name, out var tags))
                        foreach (var tag in tags)
                            item.Tags[tag.Key] = tag.Value;
                    return item;
                })
                .ToList();

            return AsyncPageable<SecretProperties>.FromPages([Page<SecretProperties>.FromValues(properties, null, null!)]);
        }
    }
}
