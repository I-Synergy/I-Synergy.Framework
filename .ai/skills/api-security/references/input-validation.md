# API Input Validation Patterns

Data annotations, `IValidatableObject` custom validation, and file-upload validation for API boundaries. Load this when adding or reviewing request-model validation.

## Input Validation Patterns

### Data Annotations
```csharp
public sealed record Create{Entity}Command : ICommand<Create{Entity}Response>
{
    [Required]
    [StringLength(100, MinimumLength = 3)]
    [RegularExpression(@"^[a-zA-Z0-9\s\-]+$", ErrorMessage = "Name contains invalid characters")]
    public string Name { get; init; } = string.Empty;

    [Range(0.01, 1_000_000)]
    public decimal Amount { get; init; }

    [DataType(DataType.EmailAddress)]
    [EmailAddress]
    public string NotificationEmail { get; init; } = string.Empty;
}
```

### Custom Validation
```csharp
public sealed record Create{Entity}Command(
    string Name,
    decimal Amount,
    DateTimeOffset StartDate
) : ICommand<Create{Entity}Response>, IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // Allow the characters a name needs. Do not search for "<script>": a blocklist is bypassed easily.
        // XSS is prevented by encoding on output, which Razor does.
        if (!Regex.IsMatch(Name, @"^[\p{L}\p{N} '\-]{3,100}\z"))
        {
            yield return new ValidationResult(
                "Name contains invalid characters",
                new[] { nameof(Name) });
        }

        if (StartDate > DateTimeOffset.UtcNow.AddYears(1))
        {
            yield return new ValidationResult(
                "Start date cannot be more than 1 year in the future",
                new[] { nameof(StartDate) });
        }
    }
}
```

### File Upload Validation
```csharp
app.MapPost("/upload", async (IFormFile file) =>
{
    // Validate file
    if (file is null || file.Length == 0)
        return Results.BadRequest("No file uploaded");

    // Validate file size (10MB max)
    if (file.Length > 10 * 1024 * 1024)
        return Results.BadRequest("File too large");

    // Validate file type
    var allowedExtensions = new[] { ".pdf", ".jpg", ".png" };
    var extension = Path.GetExtension(file.FileName).ToLowerInvariant();

    if (!allowedExtensions.Contains(extension))
        return Results.BadRequest("File type not allowed");

    // Validate content type
    var allowedContentTypes = new[] { "application/pdf", "image/jpeg", "image/png" };
    if (!allowedContentTypes.Contains(file.ContentType))
        return Results.BadRequest("Invalid content type");

    // Validate file content (not just extension): check the magic bytes
    using var stream = file.OpenReadStream();
    var header = new byte[4];
    var headerLength = await stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false);
    ReadOnlySpan<byte> signature = header.AsSpan(0, headerLength);
    var signatureMatches = extension switch
    {
        ".pdf" => signature.StartsWith("%PDF"u8),
        ".png" => signature.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47 }),
        ".jpg" or ".jpeg" => signature.StartsWith(new byte[] { 0xFF, 0xD8, 0xFF }),
        _ => false,
    };
    if (!signatureMatches)
        return Results.BadRequest("File content does not match its extension");

    // Process file
    return Results.Ok();
})
.RequireAuthorization()
// The server stops reading here. The length check above runs only after the whole body was received.
.WithMetadata(new RequestSizeLimitAttribute(11 * 1024 * 1024)); // 10 MB file plus the multipart overhead
```
