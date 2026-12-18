using ISynergy.Framework.KeyVault.OpenBao.Services;
using ISynergy.Framework.KeyVault.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ISynergy.Framework.KeyVault.OpenBao.Tests.Services;

[TestClass]
public class OpenBaoVaultTokenProviderTests
{
    /// <summary>Records warnings so tests can assert that the fallback is logged.</summary>
    private sealed class CapturingLogger : ILogger<OpenBaoVaultTokenProvider>
    {
        private sealed class NoopScope : IDisposable
        {
            public void Dispose()
            {
            }
        }

        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable BeginScope<TState>(TState state) where TState : notnull => new NoopScope();

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }

    private static OpenBaoVaultTokenProvider CreateProvider(
        string? token = null,
        string? stateDirectory = null,
        bool allowRootTokenFallback = true,
        string? environment = "Development",
        ILogger<OpenBaoVaultTokenProvider>? logger = null)
    {
        var keyVaultOptions = Microsoft.Extensions.Options.Options.Create(new KeyVaultOptions { LegacyToken = token ?? string.Empty });
        var vaultStateOptions = Microsoft.Extensions.Options.Options.Create(new VaultStateOptions
        {
            StateDirectory = stateDirectory ?? ".secrets/vault-state",
            AllowRootTokenFallback = allowRootTokenFallback
        });
        return new OpenBaoVaultTokenProvider(keyVaultOptions, vaultStateOptions, logger, () => environment);
    }

    private static async Task<string> WriteStateFileAsync(string tempDir, string token, CancellationToken ct)
    {
        Directory.CreateDirectory(tempDir);
        var stateFile = Path.Combine(tempDir, "vault-state.json");
        await File.WriteAllTextAsync(stateFile, $$"""{"RootToken":"{{token}}","Keys":["key1"]}""", ct);
        return stateFile;
    }

    [TestMethod]
    public void GetToken_ReturnsTokenFromOptions_WhenConfigured()
    {
        var provider = CreateProvider(token: "my-token", allowRootTokenFallback: false);
        var token = provider.GetToken();

        Assert.AreEqual("my-token", token);
    }

    [TestMethod]
    public void GetToken_ThrowsIfFallbackDisabledAndNoToken()
    {
        var provider = CreateProvider(stateDirectory: "/nonexistent/path/that/does/not/exist", allowRootTokenFallback: false);

        var ex = Assert.ThrowsExactly<InvalidOperationException>(() => provider.GetToken());

        StringAssert.Contains(ex.Message, "AllowRootTokenFallback");
    }

    [TestMethod]
    public async Task GetToken_FallbackDisabled_DoesNotReadStateFileEvenWhenPresent()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            await WriteStateFileAsync(tempDir, "file-token", TestContext.CancellationToken);
            var provider = CreateProvider(stateDirectory: tempDir, allowRootTokenFallback: false);

            Assert.ThrowsExactly<InvalidOperationException>(() => provider.GetToken());
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [TestMethod]
    public async Task GetToken_FallbackEnabledOutsideDevelopment_IsRefused()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            await WriteStateFileAsync(tempDir, "file-token", TestContext.CancellationToken);
            var provider = CreateProvider(stateDirectory: tempDir, environment: "Production");

            var ex = Assert.ThrowsExactly<InvalidOperationException>(() => provider.GetToken());

            StringAssert.Contains(ex.Message, "Development");
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [TestMethod]
    public async Task GetToken_FallbackEnabledWithoutEnvironment_IsRefused()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            await WriteStateFileAsync(tempDir, "file-token", TestContext.CancellationToken);
            var provider = CreateProvider(stateDirectory: tempDir, environment: null);

            Assert.ThrowsExactly<InvalidOperationException>(() => provider.GetToken());
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [TestMethod]
    public void GetToken_ThrowsIfStateFileNotFound_WhenFallbackEnabledInDevelopment()
    {
        var provider = CreateProvider(stateDirectory: "/nonexistent/path/that/does/not/exist");

        Assert.ThrowsExactly<InvalidOperationException>(() => provider.GetToken());
    }

    [TestMethod]
    public async Task GetToken_FallsBackToStateFile_InDevelopmentWhenEnabled()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            await WriteStateFileAsync(tempDir, "file-token", TestContext.CancellationToken);
            var provider = CreateProvider(stateDirectory: tempDir);

            var token = provider.GetToken();

            Assert.AreEqual("file-token", token);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [TestMethod]
    public async Task GetToken_FallbackUsed_LogsWarningWithoutTheToken()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        try
        {
            await WriteStateFileAsync(tempDir, "secret-root-token", TestContext.CancellationToken);
            var logger = new CapturingLogger();
            var provider = CreateProvider(stateDirectory: tempDir, logger: logger);

            _ = provider.GetToken();

            var warnings = logger.Entries.Where(e => e.Level == LogLevel.Warning).ToList();
            Assert.HasCount(1, warnings);
            var warning = warnings[0];
            StringAssert.Contains(warning.Message, "vault-state");
            Assert.DoesNotContain("secret-root-token", warning.Message, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [TestMethod]
    public async Task GetToken_ExpandsTildePrefix_InStateDirectory()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var relPath = ".test-vault-state-" + Guid.NewGuid().ToString("N");
        var fullDir = Path.Combine(home, relPath);

        try
        {
            await WriteStateFileAsync(fullDir, "home-token", TestContext.CancellationToken);
            var provider = CreateProvider(stateDirectory: $"~/{relPath}");

            var token = provider.GetToken();

            Assert.AreEqual("home-token", token);
        }
        finally
        {
            if (Directory.Exists(fullDir))
                Directory.Delete(fullDir, recursive: true);
        }
    }

    [TestMethod]
    public async Task GetToken_ExpandsBackslashTildePrefix_InStateDirectory()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var relPath = ".test-vault-state-" + Guid.NewGuid().ToString("N");
        var fullDir = Path.Combine(home, relPath);

        try
        {
            await WriteStateFileAsync(fullDir, "home-token", TestContext.CancellationToken);
            var provider = CreateProvider(stateDirectory: "~\\" + relPath);

            var token = provider.GetToken();

            Assert.AreEqual("home-token", token);
        }
        finally
        {
            if (Directory.Exists(fullDir))
                Directory.Delete(fullDir, recursive: true);
        }
    }

    public TestContext TestContext { get; set; }
}
