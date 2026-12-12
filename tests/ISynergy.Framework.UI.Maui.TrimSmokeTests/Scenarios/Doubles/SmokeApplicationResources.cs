using ISynergy.Framework.UI.Resources.Styles;
using Microsoft.Maui.Controls;

namespace ISynergy.Framework.UI.Maui.TrimSmokeTests.Doubles;

/// <summary>
/// Makes sure the running application's resources contain the library's <c>Generic</c> dictionary, which the library's
/// windows (dialog templates) refer to by <c>StaticResource</c>.
/// </summary>
/// <remarks>
/// It never creates an application: creating one replaces <c>Application.Current</c> for the whole process, which other
/// tests in the MSTest host depend on. Scenarios that call it are marked as needing the running application.
/// </remarks>
public static class SmokeApplicationResources
{
    /// <summary>
    /// Merges <see cref="Generic"/> into the running application's resources, once. Must run on the UI thread.
    /// </summary>
    /// <exception cref="InvalidOperationException">There is no running application.</exception>
    public static void EnsureLibraryResources()
    {
        var application = Application.Current
            ?? throw new InvalidOperationException("No running application: the library's application resources are not available.");

        if (!application.Resources.MergedDictionaries.Any(dictionary => dictionary is Generic))
            application.Resources.MergedDictionaries.Add(new Generic());
    }
}
