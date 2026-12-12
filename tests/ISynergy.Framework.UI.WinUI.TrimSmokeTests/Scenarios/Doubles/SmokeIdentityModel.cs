using ISynergy.Framework.Core.Attributes;
using ISynergy.Framework.Core.Base;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

/// <summary>
/// A model whose identity is <see cref="Id"/>. Used to check identity equality, hashing and change detection under trimming.
/// </summary>
public sealed partial class SmokeIdentityModel : ObservableClass
{
    /// <summary>
    /// Gets or sets the identity. <see cref="Guid.Empty"/> means the instance is not saved yet.
    /// </summary>
    [Identity]
    public Guid Id
    {
        get => GetValue<Guid>();
        set => SetValue(value);
    }

    /// <summary>
    /// Gets or sets the name.
    /// </summary>
    public string? Name
    {
        get => GetValue<string?>();
        set => SetValue(value);
    }
}
