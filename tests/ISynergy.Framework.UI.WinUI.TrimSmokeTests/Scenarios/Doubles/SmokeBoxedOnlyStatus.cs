using ISynergy.Framework.Core.Attributes;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

/// <summary>Only ever reached as a boxed Enum, never through a typed call.</summary>
public enum SmokeBoxedOnlyStatus
{
    [ISynergy.Framework.Core.Attributes.DescriptionAttribute("Boxed ready")]
    Ready = 0,
}
