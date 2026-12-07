using ISynergy.Framework.Core.Attributes;
using ISynergy.Framework.Core.Base;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

/// <summary>
/// A validated parent model with one validated child and one child that validation ignores.
/// </summary>
public sealed partial class SmokeNestedParentModel : ObservableValidatedClass
{
    /// <summary>
    /// Gets or sets the validated child.
    /// </summary>
    public SmokeNestedChildModel? Child { get; set; }

    /// <summary>
    /// Gets or sets the child that <see cref="IgnoreValidationAttribute"/> excludes from validation.
    /// </summary>
    [IgnoreValidation]
    public SmokeNestedChildModel? Ignored { get; set; }
}
