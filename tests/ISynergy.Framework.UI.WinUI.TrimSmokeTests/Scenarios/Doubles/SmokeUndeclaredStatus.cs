namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

/// <summary>
/// An enum with a description attribute that no scenario registers. Through an <see cref="System.Enum"/>-typed caller it
/// yields its member name; through a typed caller it yields its attribute text.
/// </summary>
public enum SmokeUndeclaredStatus
{
    [ISynergy.Framework.Core.Attributes.DescriptionAttribute("Declared text")]
    Ready = 0,
}
