namespace ISynergy.Framework.Skills.EntityFramework.Examples;

/// <summary>
/// Ambient tenant for the examples. A real host sets it per request from its own tenant source.
/// </summary>
public static class AmbientTenant
{
    private static readonly AsyncLocal<Guid> Current = new();

    public static Guid Id
    {
        get => Current.Value;
        set => Current.Value = value;
    }
}
