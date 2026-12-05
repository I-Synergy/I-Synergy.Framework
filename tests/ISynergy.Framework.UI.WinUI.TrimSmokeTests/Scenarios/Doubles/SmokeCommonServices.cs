using ISynergy.Framework.Core.Abstractions.Services;
using ISynergy.Framework.Globalization.Abstractions.Services;
using ISynergy.Framework.Core.Services;
using ISynergy.Framework.Globalization.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

/// <summary>
/// <see cref="ICommonServices"/> built from the framework's own services. Application lifecycle calls are no-ops.
/// </summary>
public sealed class SmokeCommonServices : ICommonServices
{
    /// <summary>
    /// Initializes the services. The language service becomes the default one for <c>LanguageResource</c> markup.
    /// </summary>
    public SmokeCommonServices()
    {
        LanguageService = new LanguageService();
        InfoService = new InfoService();
        BusyService = new BusyService(LanguageService);
        MessengerService = new MessengerService(NullLogger<MessengerService>.Instance);
        ExceptionHandlerService = new SmokeExceptionHandlerService();
    }

    /// <inheritdoc />
    public ILanguageService LanguageService { get; }

    /// <inheritdoc />
    public IInfoService InfoService { get; }

    /// <inheritdoc />
    public IBusyService BusyService { get; }

    /// <inheritdoc />
    public IMessengerService MessengerService { get; }

    /// <inheritdoc />
    public IExceptionHandlerService ExceptionHandlerService { get; }

    /// <inheritdoc />
    public void RestartApplication()
    {
    }

    /// <inheritdoc />
    public void QuitApplication()
    {
    }
}
