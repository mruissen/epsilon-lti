namespace Epsilon.Host.WebApi.ErrorReporting;

/// <summary>
/// Sends the waiting reports to the webhook, one at a time.
/// </summary>
public partial class ErrorReportService : BackgroundService
{
    public const int MaxAttempts = 3;
    public static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(1);

    private readonly ErrorReportQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ErrorReportService> _logger;

    public ErrorReportService(ErrorReportQueue queue, IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<ErrorReportService> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var report in _queue.ReadAll(stoppingToken))
        {
            for (var attempt = 1; !await TrySend(report, stoppingToken) && attempt < MaxAttempts; attempt++)
            {
                await Task.Delay(RetryDelay, _timeProvider, stoppingToken);
            }
        }
    }

    private async Task<bool> TrySend(ErrorReport report, CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            await scope.ServiceProvider.GetRequiredService<ErrorReportClient>().Send(report, cancellationToken);

            return true;
        }
#pragma warning disable CA1031 // An exception here would stop the whole API.
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
#pragma warning restore CA1031
        {
            LogNotSent(exception, report.Message);
            return false;
        }
    }

    // Not an error, because that would be reported as well and fail again.
    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not report the error '{ReportedMessage}'")]
    private partial void LogNotSent(Exception exception, string reportedMessage);
}
