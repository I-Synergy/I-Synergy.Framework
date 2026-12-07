namespace ISynergy.Framework.EntityFramework.Fixtures;

/// <summary>
/// A static tenant source, used as a method group.
/// </summary>
internal static class StaticTenant
{
    public static Guid GetTenantId() => Guid.Empty;
}
