namespace ISynergy.Framework.Skills.Notifications.Examples;

/// <summary>Stands for the user entity of the consuming application.</summary>
public sealed class AppUser
{
    public Guid Id { get; set; }

    public string Email { get; set; } = string.Empty;
}
