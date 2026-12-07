using ISynergy.Framework.Core.Abstractions.Base;
using ISynergy.Framework.Core.Base;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

/// <summary>
/// A validated child model: <see cref="Name"/> is required.
/// </summary>
public sealed partial class SmokeNestedChildModel : ObservableValidatedClass
{
    /// <summary>
    /// Initializes the model and its validator.
    /// </summary>
    public SmokeNestedChildModel()
    {
        Validator = new Action<IObservableValidatedClass>(_ =>
        {
            if (string.IsNullOrEmpty(Name))
                AddValidationError(nameof(Name), "Name is required.");
        });
    }

    /// <summary>
    /// Gets or sets the name.
    /// </summary>
    public string? Name { get; set; }
}
