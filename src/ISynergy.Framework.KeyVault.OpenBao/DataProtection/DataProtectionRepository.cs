using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Xml;
using System.Xml.Linq;
using VaultSharp;
using VaultSharp.Core;
using VaultSharp.V1.Commons;
using VaultSharp.V1.SecretsEngines.KeyValue.V2;

namespace ISynergy.Framework.KeyVault.OpenBao.DataProtection;

/// <summary>
/// Stores ASP.NET Core Data Protection keys in OpenBao KV v2.
/// Keys are stored at {mountPoint}/{keyPath}/{friendlyName} as JSON: { "xml": "&lt;key /&gt;" }
/// </summary>
public class DataProtectionRepository : IXmlRepository
{
    private readonly IVaultClient _vaultClient;
    private readonly string _keyPath;
    private readonly string _mountPoint;
    private readonly ILogger<DataProtectionRepository> _logger;

    public DataProtectionRepository(
        IVaultClient vaultClient,
        string keyPath,
        string mountPoint,
        ILogger<DataProtectionRepository> logger)
    {
        _vaultClient = vaultClient;
        _keyPath = keyPath;
        _mountPoint = mountPoint;
        _logger = logger;
    }

    /// <summary>
    /// Reads every data protection key from OpenBao.
    /// </summary>
    /// <returns>The stored keys. An empty collection is returned only when the key path does not exist yet.</returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the key list cannot be read, a key cannot be read, or a stored key is not valid XML. The keys are
    /// never returned partially: Data Protection creates a new key when it finds too few, which would make existing
    /// protected data unreadable.
    /// </exception>
    public IReadOnlyCollection<XElement> GetAllElements()
    {
        var elements = new List<XElement>();

        Secret<ListInfo> paths;
        try
        {
            paths = _vaultClient.V1.Secrets.KeyValue.V2
                .ReadSecretPathsAsync(_keyPath, mountPoint: _mountPoint)
                .GetAwaiter().GetResult();
        }
        catch (VaultApiException ex) when (ex.HttpStatusCode == HttpStatusCode.NotFound)
        {
            // No keys have been stored yet.
            _logger.LogInformation(ex, "No data protection keys exist in OpenBao at path {KeyPath}", _keyPath);
            return elements.AsReadOnly();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to list data protection keys from OpenBao at path {KeyPath}", _keyPath);
            throw new InvalidOperationException($"Failed to list data protection keys from OpenBao at path '{_keyPath}'.", ex);
        }

        foreach (var keyName in paths.Data.Keys)
        {
            Secret<SecretData<Dictionary<string, string>>> secret;
            try
            {
                secret = _vaultClient.V1.Secrets.KeyValue.V2
                    .ReadSecretAsync<Dictionary<string, string>>($"{_keyPath}/{keyName}", mountPoint: _mountPoint)
                    .GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to read data protection key {KeyName} from OpenBao", keyName);
                throw new InvalidOperationException($"Failed to read data protection key '{keyName}' from OpenBao.", ex);
            }

            if (!secret.Data.Data.TryGetValue("xml", out var xml) || string.IsNullOrEmpty(xml))
            {
                _logger.LogError("Data protection key {KeyName} in OpenBao has no XML value", keyName);
                throw new InvalidOperationException($"Data protection key '{keyName}' in OpenBao has no XML value.");
            }

            try
            {
                elements.Add(XElement.Parse(xml));
            }
            catch (XmlException ex)
            {
                _logger.LogError(ex, "Data protection key {KeyName} in OpenBao is not valid XML", keyName);
                throw new InvalidOperationException($"Data protection key '{keyName}' in OpenBao is not valid XML.", ex);
            }
        }

        return elements.AsReadOnly();
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        var data = new Dictionary<string, object>
        {
            ["xml"] = element.ToString(SaveOptions.DisableFormatting)
        };

        _vaultClient.V1.Secrets.KeyValue.V2
            .WriteSecretAsync($"{_keyPath}/{friendlyName}", data, mountPoint: _mountPoint)
            .GetAwaiter().GetResult();

        _logger.LogDebug("Stored data protection key {FriendlyName} to OpenBao", friendlyName);
    }
}
