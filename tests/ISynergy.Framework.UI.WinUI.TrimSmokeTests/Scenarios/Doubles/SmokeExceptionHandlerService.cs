using ISynergy.Framework.Core.Abstractions.Services;

namespace ISynergy.Framework.UI.WinUI.TrimSmokeTests.Doubles;

/// <summary>
/// <see cref="IExceptionHandlerService"/> that records the last exception instead of showing it.
/// </summary>
public sealed class SmokeExceptionHandlerService : IExceptionHandlerService
{
    /// <summary>
    /// Gets the last exception passed to <see cref="HandleException"/>.
    /// </summary>
    public Exception? LastException { get; private set; }

    /// <inheritdoc />
    public void HandleException(Exception exception) => LastException = exception;
}
