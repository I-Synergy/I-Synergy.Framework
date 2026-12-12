using Microsoft.Extensions.Logging;


namespace ISynergy.Framework.Core.Extensions;
public static class LoggerExtensions
{
    public static LogLevel CurrentLogLevel(this ILogger logger)
    {
        return Enum.GetValues<LogLevel>().FirstOrDefault(logLevel => logger.IsEnabled(logLevel), LogLevel.None);
    }
}
