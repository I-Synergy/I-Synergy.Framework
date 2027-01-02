namespace ISynergy.Framework.Skills.Notifications.Examples;

/// <summary>Stands for the account service of the consuming application.</summary>
public interface IAccount
{
    Task<string?> GetAccessTokenAsync(CancellationToken cancellationToken);
}
