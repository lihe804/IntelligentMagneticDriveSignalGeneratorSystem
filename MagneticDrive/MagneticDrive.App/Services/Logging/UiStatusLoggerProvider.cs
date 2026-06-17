using Microsoft.Extensions.Logging;

namespace MagneticDrive.Services.Logging;

public sealed class UiStatusLoggerProvider : ILoggerProvider
{
    private readonly ApplicationLogStore _logStore;
    private bool _disposed;

    public UiStatusLoggerProvider(ApplicationLogStore logStore)
    {
        _logStore = logStore;
    }

    public ILogger CreateLogger(string categoryName)
    {
        return new UiStatusLogger(categoryName, _logStore, () => _disposed);
    }

    public void Dispose()
    {
        _disposed = true;
    }

    private sealed class UiStatusLogger : ILogger
    {
        private readonly string _categoryName;
        private readonly ApplicationLogStore _logStore;
        private readonly Func<bool> _isDisposed;

        public UiStatusLogger(string categoryName, ApplicationLogStore logStore, Func<bool> isDisposed)
        {
            _categoryName = categoryName;
            _logStore = logStore;
            _isDisposed = isDisposed;
        }

        public IDisposable BeginScope<TState>(TState state) where TState : notnull
        {
            return NullScope.Instance;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return !_isDisposed() && logLevel != LogLevel.None;
        }

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
                return;

            var message = formatter(state, exception);
            if (string.IsNullOrWhiteSpace(message))
                return;

            _logStore.Add(logLevel, _categoryName, message);
        }
    }

    private sealed class NullScope : IDisposable
    {
        public static readonly NullScope Instance = new();

        public void Dispose()
        {
        }
    }
}
