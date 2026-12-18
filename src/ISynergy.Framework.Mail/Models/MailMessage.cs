namespace ISynergy.Framework.Mail.Models;

/// <summary>
/// Mail message model.
/// </summary>
public class MailMessage
{
    /// <summary>
    /// Gets the email address from.
    /// </summary>
    /// <value>The email address from.</value>
    public string? EmailAddressFrom { get; private set; }

    /// <summary>
    /// Gets the email addresses to.
    /// </summary>
    /// <value>The email addresses to.</value>
    public IReadOnlyList<string> EmailAddressesTo { get; }

    /// <summary>
    /// Gets or sets the email addresses cc.
    /// </summary>
    /// <value>The email addresses cc.</value>
    public IReadOnlyList<string> EmailAddressesCc { get; private set; } = [];

    /// <summary>
    /// Gets or sets the email addresses BCC.
    /// </summary>
    /// <value>The email addresses BCC.</value>
    public IReadOnlyList<string> EmailAddressesBcc { get; private set; } = [];

    /// <summary>
    /// Gets the subject.
    /// </summary>
    /// <value>The subject.</value>
    public string Subject { get; }

    /// <summary>
    /// Gets the message body.
    /// </summary>
    /// <value>The message.</value>
    /// <remarks>
    /// <strong>Security notice:</strong> When <see cref="ContentType"/> is set to an HTML MIME type,
    /// callers are responsible for sanitizing user-supplied content before assigning it here.
    /// Unsanitized HTML may enable XSS or content-injection attacks in email clients that render HTML.
    /// </remarks>
    public string Message { get; }

    /// <summary>
    /// Gets a value indicating whether [send copy].
    /// </summary>
    /// <value><c>true</c> if [send copy]; otherwise, <c>false</c>.</value>
    public bool SendCopy { get; }

    private string _tag = string.Empty;
    private string _contentType = string.Empty;

    /// <summary>
    /// Gets or sets the tag. Control characters (including CR and LF) are rejected because the tag is sent as a header value.
    /// </summary>
    /// <value>The tag.</value>
    /// <exception cref="ArgumentException">Thrown when the value contains a control character.</exception>
    public string Tag
    {
        get => _tag;
        set
        {
            ValidateHeaderValue(value, nameof(Tag));
            _tag = value ?? string.Empty;
        }
    }

    /// <summary>
    /// Gets or sets the type of the content. Control characters (including CR and LF) are rejected because the value is sent as a header.
    /// </summary>
    /// <value>The type of the content.</value>
    /// <exception cref="ArgumentException">Thrown when the value contains a control character.</exception>
    public string ContentType
    {
        get => _contentType;
        set
        {
            ValidateHeaderValue(value, nameof(ContentType));
            _contentType = value ?? string.Empty;
        }
    }

    /// <summary>
    /// Constructor of MailMessage.
    /// </summary>
    /// <param name="emailAddressesTo">The email addresses to. Each address is validated to reject header-injection characters.</param>
    /// <param name="subject">The subject.</param>
    /// <param name="message">The message.</param>
    /// <param name="sendCopy">if set to <c>true</c> [send copy].</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="emailAddressesTo"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Thrown when any address in <paramref name="emailAddressesTo"/> is null, empty, or contains header-injection characters (<c>\r</c>, <c>\n</c>, or <c>;</c>), or when <paramref name="subject"/> contains a control character.</exception>
    public MailMessage(List<string> emailAddressesTo, string subject, string message, bool sendCopy)
    {
        ArgumentNullException.ThrowIfNull(emailAddressesTo);

        foreach (var address in emailAddressesTo)
            ValidateEmailAddress(address);

        ValidateHeaderValue(subject, nameof(subject));

        // Copy the list so that later changes to the caller's list cannot bypass the validation above.
        EmailAddressesTo = emailAddressesTo.ToList().AsReadOnly();
        Subject = subject;
        Message = message;
        SendCopy = sendCopy;
    }

    /// <summary>
    /// Sets the sender address, validating it to reject header-injection characters.
    /// When no sender is set, the provider's configured sender address is used.
    /// </summary>
    /// <param name="address">The sender email address.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="address"/> is null, empty, or contains header-injection characters.</exception>
    public void SetFrom(string address)
    {
        ValidateEmailAddress(address);
        EmailAddressFrom = address;
    }

    /// <summary>
    /// Sets the CC (carbon copy) recipients, validating each address to reject header-injection characters.
    /// </summary>
    /// <param name="addresses">The CC email addresses to set.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="addresses"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Thrown when any address is null, empty, or contains header-injection characters.</exception>
    public void SetCc(IEnumerable<string> addresses)
    {
        ArgumentNullException.ThrowIfNull(addresses);
        var list = addresses.ToList();
        foreach (var address in list)
            ValidateEmailAddress(address);
        EmailAddressesCc = list.AsReadOnly();
    }

    /// <summary>
    /// Sets the BCC (blind carbon copy) recipients, validating each address to reject header-injection characters.
    /// </summary>
    /// <param name="addresses">The BCC email addresses to set.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="addresses"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Thrown when any address is null, empty, or contains header-injection characters.</exception>
    public void SetBcc(IEnumerable<string> addresses)
    {
        ArgumentNullException.ThrowIfNull(addresses);
        var list = addresses.ToList();
        foreach (var address in list)
            ValidateEmailAddress(address);
        EmailAddressesBcc = list.AsReadOnly();
    }

    /// <summary>
    /// Validates that an email address is non-null, non-empty, and does not contain SMTP header-injection characters.
    /// </summary>
    /// <param name="address">The email address to validate.</param>
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="address"/> is null, empty, or contains <c>\r</c>, <c>\n</c>, or <c>;</c>.
    /// </exception>
    public static void ValidateEmailAddress(string address)
    {
        if (string.IsNullOrWhiteSpace(address))
            throw new ArgumentException("Email address must not be null or empty.", nameof(address));

        if (address.Contains('\r', StringComparison.Ordinal) ||
            address.Contains('\n', StringComparison.Ordinal) ||
            address.Contains(';', StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "Email address contains invalid characters (CR, LF, or semicolon) that could be used for header injection.",
                nameof(address));
        }
    }

    /// <summary>
    /// Validates a value that is written into an SMTP or API header (subject, tag, content type).
    /// Any control character, including CR, LF and NUL, is rejected so the value cannot start a new header.
    /// </summary>
    /// <param name="value">The value to validate. <c>null</c> is accepted and treated as empty by the caller.</param>
    /// <param name="paramName">The name reported in the exception.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="value"/> contains a control character.</exception>
    public static void ValidateHeaderValue(string? value, string paramName)
    {
        if (value is null)
            return;

        foreach (var c in value)
        {
            if (char.IsControl(c))
                throw new ArgumentException(
                    "Header value contains a control character (such as CR, LF or NUL) that could be used for header injection.",
                    paramName);
        }
    }
}
