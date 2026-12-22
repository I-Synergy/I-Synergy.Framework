# Security Compliance
Compliance frameworks and control mapping (GDPR, SOC 2, ISO 27001, HIPAA). Load this when a feature must satisfy a regulatory control.

### GDPR (General Data Protection Regulation)

**Requirements:**
- Right to access
- Right to erasure (right to be forgotten)
- Data portability
- Consent management
- Data breach notification

**Implementation:**
```csharp
// File: {ApplicationName}.Services.API/Controllers/PrivacyController.cs

/// <summary>
/// GDPR compliance endpoints.
/// </summary>
[ApiController]
[Route("api/privacy")]
public sealed class PrivacyController : ControllerBase
{
    private readonly ICommandHandler<ExportUserDataCommand, ExportUserDataResponse> _exportHandler;
    private readonly ICommandHandler<DeleteUserDataCommand, DeleteUserDataResponse> _deleteHandler;

    /// <summary>
    /// Right to access - export user data.
    /// </summary>
    [HttpGet("export")]
    [Authorize]
    public async Task<IActionResult> ExportUserData(
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (userId == null)
            return Unauthorized();

        var command = new ExportUserDataCommand(Guid.Parse(userId));
        var result = await _exportHandler.HandleAsync(command, cancellationToken);

        return File(
            result.Data,
            "application/json",
            $"user-data-{userId}.json");
    }

    /// <summary>
    /// Right to be forgotten - delete user data.
    /// </summary>
    [HttpDelete("delete-account")]
    [Authorize]
    public async Task<IActionResult> DeleteUserData(
        CancellationToken cancellationToken)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (userId == null)
            return Unauthorized();

        var command = new DeleteUserDataCommand(Guid.Parse(userId));
        await _deleteHandler.HandleAsync(command, cancellationToken);

        return NoContent();
    }
}
```

### SOC 2 (Service Organization Control 2)

**Trust Service Criteria:**
- Security
- Availability
- Processing Integrity
- Confidentiality
- Privacy

**Implementation:**
```csharp
// Audit logging for SOC 2 compliance

public sealed class AuditLogger
{
    private readonly ILogger<AuditLogger> _logger;

    public void LogDataAccess(Guid userId, string resourceType, Guid resourceId, string action)
    {
        _logger.LogInformation(
            "[AUDIT] User {UserId} performed {Action} on {ResourceType} {ResourceId}",
            userId, action, resourceType, resourceId);
    }

    public void LogConfigurationChange(Guid userId, string configKey, string oldValue, string newValue)
    {
        _logger.LogWarning(
            "[AUDIT] User {UserId} changed configuration {ConfigKey} from {OldValue} to {NewValue}",
            userId, configKey, MaskSensitive(oldValue), MaskSensitive(newValue));
    }

    public void LogSecurityEvent(string eventType, string details)
    {
        _logger.LogWarning(
            "[AUDIT] Security event: {EventType} - {Details}",
            eventType, details);
    }

    private static string MaskSensitive(string value)
    {
        // Never log any part of a secret: first and last characters narrow a brute-force search
        return "****";
    }
}
```

### ISO 27001 (Information Security Management)

**Requirements:**
- Information security policy
- Risk assessment
- Asset management
- Access control
- Cryptography
- Physical security
- Operations security
- Communications security
- System acquisition and maintenance
- Supplier relationships
- Incident management
- Business continuity

### HIPAA (Health Insurance Portability and Accountability Act)

**For healthcare applications:**

```csharp
// PHI (Protected Health Information) encryption with AES-256-GCM (authenticated encryption).
// Same layout as DataEncryptionService in encryption-and-pki.md: nonce || ciphertext || tag.

public sealed class PHIEncryptionService
{
    private const int NonceSize = 12; // 96-bit nonce, required by GCM
    private const int TagSize = 16;   // 128-bit authentication tag
    private readonly byte[] _key;

    public PHIEncryptionService(IConfiguration configuration)
    {
        // 32-byte (256-bit) key from a secret store
        _key = Convert.FromBase64String(configuration["Encryption:PHIKey"]!);
    }

    public string EncryptPHI(string plaintext)
    {
        var plaintextBytes = Encoding.UTF8.GetBytes(plaintext);
        var output = new byte[NonceSize + plaintextBytes.Length + TagSize];
        var nonce = output.AsSpan(0, NonceSize);
        RandomNumberGenerator.Fill(nonce); // a fresh nonce for every message

        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, plaintextBytes, output.AsSpan(NonceSize, plaintextBytes.Length), output.AsSpan(^TagSize..));

        return Convert.ToBase64String(output);
    }

    public string DecryptPHI(string encoded)
    {
        var data = Convert.FromBase64String(encoded);
        if (data.Length < NonceSize + TagSize)
            throw new CryptographicException("The encrypted value is too short");

        var plaintext = new byte[data.Length - NonceSize - TagSize];

        using var aes = new AesGcm(_key, TagSize);
        // Throws CryptographicException when the value was changed: never return partly decrypted data
        aes.Decrypt(data.AsSpan(0, NonceSize), data.AsSpan(NonceSize, plaintext.Length), data.AsSpan(^TagSize..), plaintext);

        return Encoding.UTF8.GetString(plaintext);
    }
}
```

---

