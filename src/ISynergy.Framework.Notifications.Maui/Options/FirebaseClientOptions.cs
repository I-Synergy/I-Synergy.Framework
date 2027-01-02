namespace ISynergy.Framework.Notifications.Maui.Options;

/// <summary>
/// The values of an Android application in a Firebase project, from its <c>google-services.json</c>. They are not secret: every
/// installation contains them.
/// </summary>
public sealed class FirebaseClientOptions
{
    /// <summary>Gets or sets the identifier of the project: <c>project_id</c>.</summary>
    public string ProjectId { get; set; } = string.Empty;

    /// <summary>Gets or sets the identifier of the application: <c>mobilesdk_app_id</c>.</summary>
    public string ApplicationId { get; set; } = string.Empty;

    /// <summary>Gets or sets the key for the services of the project: <c>current_key</c>.</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>Gets or sets the number of the project: <c>project_number</c>.</summary>
    public string SenderId { get; set; } = string.Empty;

    /// <summary>Gets a value indicating whether every value is filled in.</summary>
    internal bool IsConfigured =>
        !string.IsNullOrWhiteSpace(ProjectId)
        && !string.IsNullOrWhiteSpace(ApplicationId)
        && !string.IsNullOrWhiteSpace(ApiKey)
        && !string.IsNullOrWhiteSpace(SenderId);
}
