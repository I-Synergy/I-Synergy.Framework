using Microsoft.Extensions.Logging;

namespace ISynergy.Framework.UI.Maui.Settings;

/// <summary>
/// An <see cref="ILogger"/> that keeps every formatted message, so tests can assert that a failure names the setting.
/// </summary>
internal sealed class CapturingLogger : ILogger
{
    private readonly List<string> _messages = [];

    /// <summary>Gets the formatted messages, including the exception message when one is logged.</summary>
    public IReadOnlyList<string> Messages => _messages;

    /// <inheritdoc />
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    /// <inheritdoc />
    public bool IsEnabled(LogLevel logLevel) => true;

    /// <inheritdoc />
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        var message = formatter(state, exception);
        _messages.Add(exception is null ? message : $"{message} | {exception.GetType().Name}: {exception.Message}");
    }
}
