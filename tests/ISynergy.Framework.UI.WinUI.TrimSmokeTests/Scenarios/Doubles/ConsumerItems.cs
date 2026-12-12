using System.Collections.ObjectModel;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

/// <summary>
/// A collection a consumer binds to <c>ItemsSource</c>. It is <c>partial</c> for the same reason as <see cref="ConsumerCommand"/>.
/// </summary>
public sealed partial class ConsumerItems : ObservableCollection<object?>
{
}
