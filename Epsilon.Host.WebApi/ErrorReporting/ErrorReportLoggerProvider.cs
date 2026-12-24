using System.Globalization;
using Epsilon.Host.WebApi.Options;
using Microsoft.Extensions.Options;

namespace Epsilon.Host.WebApi.ErrorReporting;

/// <summary>
/// Turns everything that is logged as an error into a report for the webhook.
/// </summary>
[ProviderAlias("ErrorReporting")]
public sealed class ErrorReportLoggerProvider : ILoggerProvider
{
    private readonly ErrorReportQueue _queue;
    private readonly TimeProvider _timeProvider;
    private readonly bool _isEnabled;
    private readonly string _serverDomain;

    public ErrorReportLoggerProvider(ErrorReportQueue queue, TimeProvider timeProvider, IOptions<ErrorReportingOptions> options, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(options);

        _queue = queue;
        _timeProvider = timeProvider;
        _isEnabled = options.Value.WebhookUrl != null;
        _serverDomain = configuration.GetValue<Uri>("Lti:TargetUri")?.Host ?? string.Empty;
    }

    public ILogger CreateLogger(string categoryName)
    {
        return new ErrorReportLogger(this, categoryName);
    }

    public void Dispose()
    {
        // Nothing to clean up, but every logger provider has to be disposable.
    }

    private sealed class ErrorReportLogger : ILogger
    {
        private readonly ErrorReportLoggerProvider _provider;
        private readonly string _category;

        public ErrorReportLogger(ErrorReportLoggerProvider provider, string category)
        {
            _provider = provider;
            _category = category;
        }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return _provider._isEnabled && logLevel is LogLevel.Error or LogLevel.Critical;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel))
            {
                return;
            }

            _provider._queue.Add(new ErrorReport(
                formatter(state, exception),
                _provider._timeProvider.GetUtcNow(),
                logLevel.ToString(),
                _category,
                eventId.Id.ToString(CultureInfo.InvariantCulture),
                eventId.Name ?? string.Empty,
                exception?.ToString() ?? string.Empty,
                _provider._serverDomain
            ));
        }
    }
}
