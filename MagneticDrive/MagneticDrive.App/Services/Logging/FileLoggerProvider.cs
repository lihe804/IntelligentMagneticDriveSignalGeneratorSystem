using System.Globalization;
using System.IO;
using Microsoft.Extensions.Logging;

namespace MagneticDrive.Services.Logging;

public sealed class FileLoggerProvider : ILoggerProvider
{
    private readonly object _sync = new();
    private readonly string _logFilePath;
    private bool _disposed;

    public FileLoggerProvider(string basePath)
    {
        var logDirectory = Path.Combine(basePath, "logs");
        Directory.CreateDirectory(logDirectory);
        _logFilePath = Path.Combine(logDirectory, $"magneticdrive-{DateTime.Now:yyyyMMdd}.log");
    }

    public ILogger CreateLogger(string categoryName)
    {
        return new FileLogger(categoryName, WriteLine, () => _disposed);
    }

    public void Dispose()
    {
        _disposed = true;
    }

    private void WriteLine(string line)
    {
        lock (_sync)
        {
            File.AppendAllText(_logFilePath, line + Environment.NewLine);
        }
    }

    private sealed class FileLogger : ILogger
    {
        private readonly string _categoryName;
        private readonly Action<string> _writeLine;
        private readonly Func<bool> _isDisposed;

        public FileLogger(string categoryName, Action<string> writeLine, Func<bool> isDisposed)
        {
            _categoryName = categoryName;
            _writeLine = writeLine;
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
            if (string.IsNullOrWhiteSpace(message) && exception is null)
                return;

            var timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture);
            var line = $"{timestamp} [{logLevel}] {_categoryName}: {message}";
            if (exception is not null)
                line += Environment.NewLine + exception;

            _writeLine(line);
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
