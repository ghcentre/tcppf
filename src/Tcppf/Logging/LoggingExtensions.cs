using System.Diagnostics.CodeAnalysis;

namespace Tcppf.Logging;

internal static class LoggingExtensions
{
    extension(ILogger logger)
    {
        public void LogTraceLazy(string? message, Func<object?[]> argsFactory) =>
            Log(logger, LogLevel.Trace, message, argsFactory);

        public void LogDebugLazy(string? message, Func<object?[]> argsFactory) =>
            Log(logger, LogLevel.Debug, message, argsFactory);

        public void LogDebugLazy(Exception? exception, string? message, Func<object?[]> argsFactory) =>
            Log(logger, LogLevel.Debug, exception, message, argsFactory);

        public void LogInformationLazy(string? message, Func<object?[]> argsFactory) =>
            Log(logger, LogLevel.Information, message, argsFactory);
        
        public void LogWarningLazy(string? message, Func<object?[]> argsFactory) =>
            Log(logger, LogLevel.Warning, message, argsFactory);

        public void LogErrorLazy(string? message, Func<object?[]> argsFactory) =>
            Log(logger, LogLevel.Error, message, argsFactory);

        public void LogCriticalLazy(string? message, Func<object?[]> argsFactory) =>
            Log(logger, LogLevel.Critical, message, argsFactory);
    }

    [SuppressMessage("Usage", "CA2254:Template should be a static expression", Justification = "<Pending>")]
    private static void Log(ILogger logger, LogLevel logLevel, string? message, Func<object?[]> argsFactory)
    {
        if (logger.IsEnabled(logLevel))
        {
            ArgumentNullException.ThrowIfNull(argsFactory);
            logger.Log(logLevel, message, argsFactory());
        }
    }

    [SuppressMessage("Usage", "CA2254:Template should be a static expression", Justification = "<Pending>")]
    private static void Log(ILogger logger, LogLevel logLevel, Exception? exception, string? message, Func<object?[]> argsFactory)
    {
        if (logger.IsEnabled(logLevel))
        {
            ArgumentNullException.ThrowIfNull(argsFactory);
            logger.Log(logLevel, exception, message, argsFactory());
        }
    }
}
