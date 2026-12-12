using ISynergy.Framework.Core.Attributes;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

/// <summary>
/// A consumer enum whose members carry description attributes. The description is read through an <see cref="Enum"/>-typed
/// caller, which is how the converters reach it at run time.
/// </summary>
public enum SmokeDescribedStatus
{
    [ISynergy.Framework.Core.Attributes.DescriptionAttribute("Not started")]
    NotStarted = 0,

    [LocalizedDescription("Search")]
    Searching = 1,

    Done = 2,
}
