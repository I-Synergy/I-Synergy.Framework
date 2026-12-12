using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Mvvm.ViewModels;
using Microsoft.Extensions.Logging;

namespace ISynergy.Framework.UI.Blazor.Tests.Extensions;

/// <summary>
/// A view model that the assembly scan of <c>ConfigureServices</c> must discover.
/// </summary>
public sealed class ScannedViewModel : ViewModel
{
    public ScannedViewModel(ICommonServices commonServices, ILogger<ViewModel> logger)
        : base(commonServices, logger)
    {
    }
}
