namespace Epsilon.Host.WebApi.TokenCheck;

/// <summary>
/// Checks the Canvas access token at startup and then every day, and logs an error for as long as it is not active.
/// </summary>
public partial class TokenCheckService : BackgroundService
{
    public static readonly TimeSpan CheckInterval = TimeSpan.FromDays(1);
    public static readonly TimeSpan RetryInterval = TimeSpan.FromHours(1);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<TokenCheckService> _logger;

    public TokenCheckService(IServiceScopeFactory scopeFactory, TimeProvider timeProvider, ILogger<TokenCheckService> logger)
    {
        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var isAnswered = await Check(stoppingToken);

            await Task.Delay(isAnswered ? CheckInterval : RetryInterval, _timeProvider, stoppingToken);
        }
    }

    /// <returns>Whether Canvas gave a clear answer. If not, the check should be repeated soon.</returns>
    private async Task<bool> Check(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var isActive = await scope.ServiceProvider.GetRequiredService<CanvasTokenClient>().CheckIsActive(cancellationToken);
            if (isActive)
            {
                LogActive();
            }

            return isActive;
        }
        catch (CanvasTokenInactiveException exception)
        {
            LogInactive(exception);
            return true;
        }
#pragma warning disable CA1031 // An exception here would stop the whole API.
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
#pragma warning restore CA1031
        {
            LogFailed(exception);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "The Canvas token is active")]
    private partial void LogActive();

    [LoggerMessage(EventName = "CanvasTokenInactive", Level = LogLevel.Error, Message = "The Canvas token of Epsilon is no longer active")]
    private partial void LogInactive(Exception exception);

    [LoggerMessage(EventName = "CanvasTokenCheckFailed", Level = LogLevel.Error, Message = "The check of the Canvas token failed")]
    private partial void LogFailed(Exception exception);
}
